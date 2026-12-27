import 'dart:async';
import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:geolocator/geolocator.dart';
import 'package:latlong2/latlong.dart';
import 'package:roadmate/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

Position fix() => Position(
  latitude: 10.5,
  longitude: 106.7,
  timestamp: DateTime.now(),
  accuracy: 4,
  altitude: 0,
  altitudeAccuracy: 0,
  heading: 0,
  headingAccuracy: 0,
  speed: 3,
  speedAccuracy: 0,
);

class _Ride extends TripRuntime {
  _Ride(super.api);
  @override
  Position get latestPosition => fix();
}

class _ResolutionClient extends http.BaseClient {
  int resolveCalls = 0;
  int cancelCalls = 0;
  final types = <String>[];

  @override
  Future<http.StreamedResponse> send(http.BaseRequest request) async {
    final path = request.url.path;
    if (path.endsWith('/alerts') && request.method == 'POST') {
      types.add(jsonDecode((request as http.Request).body)['type']);
      return http.StreamedResponse(
        Stream.value(utf8.encode(jsonEncode({'id': 'alert-1'}))),
        200,
        request: request,
      );
    }
    if (path.endsWith('/cancel')) {
      cancelCalls++;
      return http.StreamedResponse(
        Stream.value(utf8.encode('{}')),
        cancelCalls == 1 ? 503 : 200,
        request: request,
      );
    }
    if (path.endsWith('/resolve')) {
      resolveCalls++;
      return http.StreamedResponse(
        Stream.value(utf8.encode('{}')),
        resolveCalls == 1 ? 503 : 200,
        request: request,
      );
    }
    return http.StreamedResponse(
      Stream.value(utf8.encode('{}')),
      200,
      request: request,
    );
  }
}

class _DelayedCreateClient extends http.BaseClient {
  final createStarted = Completer<void>();
  final createResponse = Completer<http.StreamedResponse>();

  @override
  Future<http.StreamedResponse> send(http.BaseRequest request) {
    if (request.url.path.endsWith('/alerts') && request.method == 'POST') {
      createStarted.complete();
      return createResponse.future;
    }
    return Future.value(
      http.StreamedResponse(
        Stream.value(utf8.encode('{}')),
        200,
        request: request,
      ),
    );
  }
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  for (final type in ['lowBattery', 'offroute']) {
    test('SOS remains independent while $type is active or retrying', () async {
      SharedPreferences.setMockInitialValues({});
      final client = _ResolutionClient();
      final api = RoadMateApi(client);
      final ride = _Ride(api)..activeTripId = 'trip';
      addTearDown(ride.dispose);
      await ride.raiseAlert(type);
      if (type == 'offroute') {
        await ride.routeAlerts.resolve();
        expect(ride.routeAlerts.resolutionPending, isTrue);
      }
      await ride.raiseAlert('sos');
      expect(client.types, [type, 'sos']);
      expect(ride.alerts.type, 'sos');
      await ride.clearFinishedTripAlert('trip');
      expect(
        ride.alerts.active ||
            ride.routeAlerts.active ||
            ride.batteryAlerts.active,
        isFalse,
      );
    });
  }

  test('no GPS fix queues SOS without uploading default coordinates', () async {
    final client = _ResolutionClient();
    final alerts = SafetyAlertController(
      api: RoadMateApi(client),
      positionProvider: () async => null,
      batteryProvider: () async => null,
    );
    addTearDown(alerts.dispose);
    await alerts.raise('trip', 'sos');
    expect(alerts.queued, isTrue);
    expect(client.types, isEmpty);
    await alerts.clearAfterTripFinished('trip');
  });
  SharedPreferences.setMockInitialValues({});

  test('measures distance to route segments rather than route vertices', () {
    final distance = distanceFromRouteMeters(const LatLng(0.001, 0.005), const [
      LatLng(0, 0),
      LatLng(0, 0.01),
    ]);

    expect(distance, closeTo(111.32, 0.5));
  });

  test('requires sustained deviation and sustained recovery', () {
    final monitor = RouteDeviationMonitor();
    final start = DateTime.utc(2026, 12, 8);

    expect(monitor.update(101, start), isNull);
    expect(monitor.update(101, start.add(const Duration(seconds: 10))), isNull);
    expect(monitor.update(101, start.add(const Duration(seconds: 20))), isNull);
    expect(monitor.update(101, start.add(const Duration(seconds: 30))), isTrue);
    expect(monitor.update(50, start.add(const Duration(seconds: 40))), isNull);
    expect(monitor.update(49, start.add(const Duration(seconds: 50))), isNull);
    expect(monitor.update(49, start.add(const Duration(seconds: 60))), isNull);
    expect(monitor.update(49, start.add(const Duration(seconds: 70))), isNull);
    expect(monitor.update(49, start.add(const Duration(seconds: 80))), isFalse);
  });

  test('does not count missing GPS samples as continuous deviation', () {
    final monitor = RouteDeviationMonitor();
    final start = DateTime.utc(2026, 12, 8);

    expect(monitor.update(101, start), isNull);
    expect(monitor.update(101, start.add(const Duration(seconds: 20))), isNull);
    expect(monitor.update(101, start.add(const Duration(seconds: 40))), isNull);
  });

  test('low battery threshold is strictly below 15 percent', () {
    expect(isLowBatteryLevel(null), isFalse);
    expect(isLowBatteryLevel(15), isFalse);
    expect(isLowBatteryLevel(14), isTrue);
  });

  test('false alarm retries stay on the cancel endpoint', () async {
    final client = _ResolutionClient();
    final alerts = SafetyAlertController(
      api: RoadMateApi(client),
      positionProvider: () async => fix(),
      batteryProvider: () async => null,
    );
    addTearDown(alerts.dispose);
    await alerts.raise('trip-1', 'sos');
    await alerts.resolve(falseAlarm: true);
    expect(alerts.resolutionPending, isTrue);
    await alerts.resolve();
    expect(client.cancelCalls, 2);
    expect(client.resolveCalls, 0);
    expect(alerts.active, isFalse);
  });
  test('retries closing an alert after an offline failure', () async {
    final client = _ResolutionClient();
    final api = RoadMateApi(client, baseUrl: 'http://localhost:5000/api/v1');
    final alerts = SafetyAlertController(
      api: api,
      positionProvider: () async => fix(),
      batteryProvider: () async => null,
    );

    await alerts.raise('trip-1', 'offroute');
    await alerts.resolve();

    expect(alerts.active, isTrue);
    expect(client.resolveCalls, 1);

    await alerts.resolve();

    expect(alerts.active, isFalse);
    expect(client.resolveCalls, 2);
    api.dispose();
  });

  test(
    'clears a finished-trip alert without sending another resolve',
    () async {
      final client = _ResolutionClient();
      final api = RoadMateApi(client, baseUrl: 'http://localhost:5000/api/v1');
      final alerts = SafetyAlertController(
        api: api,
        positionProvider: () async => fix(),
        batteryProvider: () async => null,
      );
      await alerts.raise('trip-1', 'offroute');

      await alerts.clearAfterTripFinished('trip-1');

      expect(alerts.active, isFalse);
      expect(client.resolveCalls, 0);

      final restored = SafetyAlertController(
        api: api,
        positionProvider: () async => fix(),
        batteryProvider: () async => null,
      );
      await restored.restore();
      expect(restored.active, isFalse);

      alerts.dispose();
      restored.dispose();
      api.dispose();
    },
  );

  test(
    'a late server response cannot restart a disposed alert timer',
    () async {
      SharedPreferences.setMockInitialValues({});
      final client = _DelayedCreateClient();
      final api = RoadMateApi(client);
      final alerts = SafetyAlertController(
        api: api,
        positionProvider: () async => fix(),
        batteryProvider: () async => null,
      );
      final raise = alerts.raise('trip-1', 'sos');
      await client.createStarted.future;
      alerts.dispose();
      client.createResponse.complete(
        http.StreamedResponse(
          Stream.value(utf8.encode(jsonEncode({'id': 'alert-1'}))),
          200,
        ),
      );
      await raise;
      expect(alerts.nextUpdateAt, isNull);
      api.dispose();
    },
  );

  test(
    'does not restore an alert request that finishes after trip cleanup',
    () async {
      final client = _DelayedCreateClient();
      final api = RoadMateApi(client, baseUrl: 'http://localhost:5000/api/v1');
      final alerts = SafetyAlertController(
        api: api,
        positionProvider: () async => fix(),
        batteryProvider: () async => null,
      );
      final raise = alerts.raise('trip-1', 'offroute');
      await client.createStarted.future;
      await alerts.clearAfterTripFinished('trip-1');
      client.createResponse.complete(
        http.StreamedResponse(
          Stream.value(utf8.encode(jsonEncode({'id': 'alert-1'}))),
          200,
        ),
      );
      await raise;

      expect(alerts.active, isFalse);
      alerts.dispose();
      api.dispose();
    },
  );
}
