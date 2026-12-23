import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:geolocator/geolocator.dart';
import 'package:latlong2/latlong.dart';
import 'package:roadmate/main.dart';

final start = DateTime.utc(2026, 1, 1);

Position fix(
  int second,
  double lng, {
  double lat = 0,
  double heading = 90,
  double accuracy = 5,
}) => Position(
  latitude: lat,
  longitude: lng,
  timestamp: start.add(Duration(seconds: second)),
  accuracy: accuracy,
  altitude: 0,
  altitudeAccuracy: 0,
  heading: heading,
  hasHeading: heading >= 0,
  headingAccuracy: 5,
  speed: 10,
  hasSpeed: true,
  speedAccuracy: 1,
);

void main() {
  late RideGuidance ride;
  setUp(() {
    ride = RideGuidance(stops: const [LatLng(0, .001), LatLng(0, .008)])
      ..setRoute(const [LatLng(0, 0), LatLng(0, .01)], minutes: 5);
  });

  test(
    'projects onto a long segment, retaining unsnapped GPS and ordered stops',
    () {
      final raw = fix(0, .001, lat: .00005);
      ride.update(raw, 36);
      expect(ride.rider!.latitude, 0);
      expect(raw.latitude, .00005);
      expect(ride.fraction, closeTo(.1, .001));
      expect(ride.behind.last, ride.ahead.first);
      expect(ride.pendingStops, const [LatLng(0, .008)]);
      ride.update(fix(1, .002, lat: .0006), 36);
      expect(ride.rider!.latitude, .0006);
      expect(ride.offRoute, isFalse);
    },
  );

  test('rejects stale, stationary and low precision jumps', () {
    ride.update(fix(1, .001), 36);
    final point = ride.rider;
    ride.update(fix(2, .00104, heading: 270), 0);
    ride.update(fix(3, .004, accuracy: 90), 30);
    ride.update(fix(1, .009), 30);
    expect(ride.rider, point);
    expect(ride.heading, 90);
    expect(ride.offRoute, isFalse);
  });

  test(
    'falls back to travel bearing and turns the short way through north',
    () {
      ride.update(fix(0, 0, heading: -1), 35);
      ride.update(fix(1, .0001, heading: -1), 35);
      expect(ride.heading, closeTo(90, .01));
      expect(headingDelta(359, 1), 2);
      expect(headingDelta(1, 359), -2);
      ride.update(fix(10, .0002, heading: 359), 36);
      ride.update(fix(11, .0003, heading: 1), 36);
      expect(ride.heading, greaterThan(359));
    },
  );

  test('voice cues fire once per stage and advance after the turn', () {
    ride.setSteps([
      {'lat': 0, 'lng': 0, 'distanceM': 450, 'instruction': 'Đi thẳng'},
      {'lat': 0, 'lng': .004, 'distanceM': 90, 'instruction': 'Rẽ phải'},
      {'lat': 0, 'lng': .0048, 'distanceM': 100, 'instruction': 'Rẽ trái'},
    ]);
    expect(ride.update(fix(0, .0001), 50), contains('Rẽ phải'));
    expect(ride.update(fix(1, .0002), 50), isNull);
    expect(ride.update(fix(23, .0031), 50), contains('Rẽ phải'));
    expect(ride.following?['instruction'], 'Rẽ trái');
    expect(ride.zoom, greaterThan(18));
    expect(ride.update(fix(30, .0039), 50), 'Rẽ phải');
    expect(ride.next?['instruction'], 'Rẽ phải');
    ride.update(fix(32, .0042), 50);
    expect(ride.next?['instruction'], 'Rẽ trái');
  });

  test('reacquires after a long GPS gap and ignores speed jitter', () {
    ride.update(fix(0, 0), 36);
    final zoom = ride.zoom;
    ride.update(fix(1, .0001), 29);
    expect(ride.zoom, zoom);
    ride.update(fix(45, .005), 70);
    expect(ride.zoom, lessThan(zoom));
    expect(ride.fraction, closeTo(.5, .001));
    expect(ride.offRoute, isFalse);
  });

  test(
    'does not pin a rider travelling the wrong way to the planned route',
    () {
      for (var i = 0; i < 4; i++) {
        ride.update(fix(i, .003 - i * .0001, heading: 270, lat: .00005), 36);
      }
      expect(ride.offRoute, isTrue);
      expect(ride.rider!.latitude, .00005);
    },
  );

  DateTime leaveRoute() {
    for (var i = 0; i <= 3; i++) {
      ride.update(fix(i, i * .0001, lat: .001), 36);
    }
    return start.add(const Duration(seconds: 3));
  }

  test(
    'reroutes once after sustained deviation, ignores stale replies',
    () async {
      final now = leaveRoute();
      expect(ride.shouldReroute(now), isTrue);
      final pending = Completer<Map<String, dynamic>>();
      final response = ride.reroute(now, () => pending.future);
      expect(ride.shouldReroute(now), isFalse);
      ride.update(fix(4, .0004), 36);
      pending.complete({'polyline': '_p~iF~ps|U_ulLnnqC'});
      expect(await response, isFalse);
      expect(ride.points.first, const LatLng(0, 0));
      expect(ride.rerouting, isFalse);
    },
  );

  test('route survives failed request, retry updates shape and time', () async {
    final now = leaveRoute();
    final original = ride.points;
    await expectLater(
      ride.reroute(now, () async => throw StateError('offline')),
      throwsStateError,
    );
    expect(ride.points, same(original));
    expect(ride.shouldReroute(now), isFalse);
    expect(
      await ride.reroute(
        now.add(const Duration(seconds: 31)),
        () async => {'polyline': '_p~iF~ps|U_ulLnnqC', 'etaMinutes': 12},
      ),
      isTrue,
    );
    expect(ride.points.first, const LatLng(38.5, -120.2));
    expect(ride.durationMinutes, 12);
    expect(ride.offRoute, isFalse);
  });
}
