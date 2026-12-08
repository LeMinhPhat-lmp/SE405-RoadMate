import 'dart:async';
import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:latlong2/latlong.dart';
import 'package:roadmate/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

class _ResolutionClient extends http.BaseClient {
  int resolveCalls = 0;

  @override
  Future<http.StreamedResponse> send(http.BaseRequest request) async {
    final path = request.url.path;
    if (path.endsWith('/alerts') && request.method == 'POST') {
      return http.StreamedResponse(
        Stream.value(utf8.encode(jsonEncode({'id': 'alert-1'}))),
        200,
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

  test('retries closing an alert after an offline failure', () async {
    final client = _ResolutionClient();
    final api = RoadMateApi(client, baseUrl: 'http://localhost:5000/api/v1');
    final alerts = SafetyAlertController(
      api: api,
      positionProvider: () async => null,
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
        positionProvider: () async => null,
        batteryProvider: () async => null,
      );
      await alerts.raise('trip-1', 'offroute');

      await alerts.clearAfterTripFinished('trip-1');

      expect(alerts.active, isFalse);
      expect(client.resolveCalls, 0);

      final restored = SafetyAlertController(
        api: api,
        positionProvider: () async => null,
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
    'does not restore an alert request that finishes after trip cleanup',
    () async {
      final client = _DelayedCreateClient();
      final api = RoadMateApi(client, baseUrl: 'http://localhost:5000/api/v1');
      final alerts = SafetyAlertController(
        api: api,
        positionProvider: () async => null,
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
