import 'dart:async';
import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:geolocator/geolocator.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:latlong2/latlong.dart';
import 'package:roadmate/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

class _ActiveRide extends TripRuntime {
  _ActiveRide(super.api);
  @override
  bool get isTracking => true;
  @override
  Position get latestPosition => Position(
    latitude: 10.79,
    longitude: 106.7,
    timestamp: DateTime.now(),
    accuracy: 5,
    altitude: 0,
    altitudeAccuracy: 0,
    heading: 0,
    headingAccuracy: 0,
    speed: 0,
    speedAccuracy: 0,
  );
}

void main() {
  testWidgets('nearby place opens a planner with the destination filled', (
    tester,
  ) async {
    SharedPreferences.setMockInitialValues({});
    final api = RoadMateApi(
      MockClient(
        (r) async => http.Response(
          jsonEncode([
            {'name': 'Station', 'lat': 10.8, 'lng': 106.72, 'distanceM': 330},
          ]),
          200,
        ),
      ),
    );
    final runtime = TripRuntime(api);
    addTearDown(runtime.dispose);
    await tester.pumpWidget(
      MaterialApp(
        home: UtilityPage(
          api: api,
          runtime: runtime,
          current: const LatLng(10.79, 106.7),
        ),
      ),
    );
    await tester.pumpAndSettle();
    await tester.tap(find.text('Station'));
    await tester.pumpAndSettle();
    final action = find.text('Lập chuyến đến đây');
    await tester.ensureVisible(action);
    await tester.tap(action);
    await tester.pumpAndSettle();
    final planner = tester.widget<TripPlannerPage>(
      find.byType(TripPlannerPage),
    );
    expect(planner.initialDestination, {
      'name': 'Station',
      'lat': 10.8,
      'lng': 106.72,
    });
    expect(runtime.activeTripId, isNull);
    await tester.pumpWidget(const SizedBox());
  });

  testWidgets(
    'active detour preserves destination, remaining stops and old guidance on failure',
    (tester) async {
      SharedPreferences.setMockInitialValues({});
      final requests = <Map<String, dynamic>>[];
      var fail = true;
      final api = RoadMateApi(
        MockClient((r) async {
          requests.add(jsonDecode(r.body) as Map<String, dynamic>);
          return http.Response(
            fail
                ? '{}'
                : jsonEncode({'polyline': '_p~iF~ps|U_ulLnnqC', 'steps': []}),
            200,
          );
        }),
      );
      const stop = LatLng(10.8, 106.72);
      const pending = LatLng(10.9, 106.9);
      final old = RideGuidance(stops: const [LatLng(10, 106), pending])
        ..visited = 1;
      final ride = _ActiveRide(api)
        ..activeTripId = 't1'
        ..trip = {
          'destination': {'lat': 11.0, 'lng': 107.0},
          'avoidToll': true,
        }
        ..guidance = old;
      addTearDown(ride.dispose);
      await expectLater(
        ride.addNavigationStop(stop, isCurrent: () => true),
        throwsStateError,
      );
      expect(ride.guidance, same(old));
      fail = false;
      await ride.addNavigationStop(stop, isCurrent: () => true);
      expect(requests.last['waypoints'], [
        {'lat': 10.8, 'lng': 106.72},
        {'lat': 10.9, 'lng': 106.9},
      ]);
      expect(requests.last['destination'], ride.trip!['destination']);
      expect(requests.last['avoidToll'], true);
      expect(ride.guidance.pendingStops, [stop, pending]);
      expect(ride.guidance.visited, 1);
      final prefs = await SharedPreferences.getInstance();
      expect(
        jsonDecode(prefs.getString('trip_steps_t1')!)['navigationStops'],
        hasLength(3),
      );
      await expectLater(
        ride.addNavigationStop(stop, isCurrent: () => true),
        throwsStateError,
      );
      expect(requests, hasLength(2));
    },
  );

  testWidgets('empty search expands radius and remembers it', (tester) async {
    SharedPreferences.setMockInitialValues({});
    final radii = <String?>[];
    final api = RoadMateApi(
      MockClient((r) async {
        radii.add(r.url.queryParameters['radius']);
        return http.Response('[]', 200);
      }),
    );
    final page = MaterialApp(
      home: UtilityPage(api: api, current: const LatLng(10.79, 106.7)),
    );
    await tester.pumpWidget(page);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Mở rộng đến 10 km'));
    await tester.pumpAndSettle();
    expect(find.textContaining('bán kính 10 km'), findsOneWidget);
    await tester.pumpWidget(const SizedBox());
    await tester.pumpWidget(page);
    await tester.pumpAndSettle();
    expect(radii, ['5000', '10000', '10000']);
  });

  testWidgets('late fuel search cannot replace selected repair results', (
    tester,
  ) async {
    SharedPreferences.setMockInitialValues({});
    final fuel = Completer<http.Response>();
    http.Response place(String name) => http.Response(
      jsonEncode([
        {'name': name, 'lat': 10.8, 'lng': 106.72, 'distanceM': 330},
      ]),
      200,
    );
    final api = RoadMateApi(
      MockClient((r) async {
        expect(r.url.queryParameters['lat'], '10.79');
        return r.url.queryParameters['type'] == 'repair'
            ? place('Garage')
            : fuel.future;
      }),
    );
    await tester.pumpWidget(
      MaterialApp(
        theme: RoadMateTheme.dark(),
        home: UtilityPage(api: api, current: const LatLng(10.79, 106.7)),
      ),
    );
    await tester.pump();
    await tester.tap(find.text('Sửa xe'));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 300));
    expect(find.text('Garage'), findsOneWidget);
    fuel.complete(place('Fuel'));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 300));
    expect(find.text('Garage'), findsOneWidget);
    expect(find.text('Fuel'), findsNothing);
    await tester.pumpWidget(const SizedBox());
  });
}
