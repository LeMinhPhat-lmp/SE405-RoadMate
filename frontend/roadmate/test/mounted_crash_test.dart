import 'dart:convert';
import 'dart:math' as math;

import 'package:flutter_test/flutter_test.dart';
import 'package:geolocator/geolocator.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:roadmate/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

final t = DateTime.utc(2026, 12, 29);
DateTime at(int ms) => t.add(Duration(milliseconds: ms));

/// 50 Hz IMU, independent 1 Hz speed. No network, GPS or real alerts.
CrashEvent? ride(
  CrashDetector d, {
  double? before = 40,
  double? after = 0,
  double peak = 4.2,
  bool fall = false,
  bool rotateBack = false,
  bool secondary = false,
  int slideMs = 0,
  bool single = false,
  bool spinOnly = false,
  bool swapAxes = false,
  bool oscillating = false,
}) {
  for (var ms = -2000; ms <= 15000; ms += 20) {
    if (ms < 0 && ms % 1000 == 0) d.addSpeed(before, at(ms));
    if (ms > 0 && ms % 1000 == 0 && after != null) {
      d.addSpeed(ms <= slideMs ? math.max(4.0, 35 - ms / 200) : after, at(ms));
    }
    final rotating = (fall || spinOnly || rotateBack) && ms >= 0 && ms < 500;
    final angle = fall
        ? math.pi / 2 * (ms / 500).clamp(0, 1)
        : rotateBack && ms > 0 && ms < 1000
        ? math.sin(ms * math.pi / 1000)
        : oscillating && ms > 0 && ms % 40 == 0
        ? math.pi / 2
        : 0;
    final hit = ms == 0 || (!single && ms == 20) || (secondary && ms == 500);
    final a =
        9.81 *
        (hit
            ? peak
            : ms >= 40 && ms < slideMs
            ? (ms % 40 == 0 ? 1.7 : 0.4)
            : 1);
    d.addGyroscope(0, rotating ? -math.pi : 0, 0, at(ms));
    final x = a * math.sin(angle), z = a * math.cos(angle);
    final e = d.addAcceleration(swapAxes ? z : x, 0, swapAxes ? x : z, at(ms));
    if (e != null) return e;
  }
  return null;
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  test('corroborated frontal collision, repeated peaks and sudden braking', () {
    final e = ride(CrashDetector(), secondary: true)!;
    expect(e.risk, CrashRisk.emergency);
    expect(e.kind, CrashKind.impact);
    expect(e.evidence['impacts'], 2);
    expect(e.evidence['deceleration'], greaterThan(3));
    expect(e.evidence['elapsedMs'], 5000);
  });
  test('single spike and a stop only ask for confirmation', () {
    expect(ride(CrashDetector(), single: true)!.risk, CrashRisk.check);
  });
  test('low-speed sideways fall works with either mounting axis', () {
    for (final swap in [true, false]) {
      final e = ride(
        CrashDetector(),
        before: 12,
        peak: 2.8,
        fall: true,
        swapAxes: swap,
      )!;
      expect(e.kind, CrashKind.fall);
      expect(e.risk, CrashRisk.emergency);
      expect(e.evidence['tilt'], closeTo(90, 0.5));
    }
  });
  test('rapid fall without a hard shock has a separate trigger', () {
    final result = ride(CrashDetector(), peak: 1.2, fall: true);
    expect(result?.kind, CrashKind.fall);
  });
  test('a moving bike can slide more than five seconds', () {
    final e = ride(CrashDetector(), slideMs: 7000, fall: true)!;
    expect(e.risk, CrashRisk.emergency);
    expect(e.evidence['elapsedMs'], greaterThanOrEqualTo(8000));
  });
  test('a parked bike supersedes old speeds', () {
    final d = CrashDetector()..addSpeed(43, at(-8000));
    expect(ride(d, before: 0, fall: true), isNull);
  });
  test('potholes, hard braking and recovered corners do not escalate', () {
    expect(ride(CrashDetector(), after: 38), isNull);
    expect(ride(CrashDetector(), peak: 1.7), isNull);
    expect(
      ride(CrashDetector(), rotateBack: true, peak: 1.2, after: 40),
      isNull,
    );
    expect(ride(CrashDetector(), spinOnly: true, peak: 1.1, after: 40), isNull);
  });
  test('GPS loss after impact is unknown, rotation can corroborate a fall', () {
    final e = ride(CrashDetector(), after: null)!;
    expect(e.risk, CrashRisk.check);
    expect(e.evidence.containsKey('after'), isFalse);
    expect(
      ride(CrashDetector(), after: null, fall: true)!.risk,
      CrashRisk.emergency,
    );
    expect(
      ride(CrashDetector(), before: null, after: null, fall: true)!.risk,
      CrashRisk.check,
    );
  });
  test('moderate shock with rapid deceleration triggers a check', () {
    expect(ride(CrashDetector(), peak: 2.8)!.risk, CrashRisk.check);
  });
  test('direction changes despite constant magnitude are not stillness', () {
    expect(ride(CrashDetector(), oscillating: true), isNull);
  });
  test(
    'out-of-order, missing, stale and future readings cannot prove a stop',
    () {
      final d = CrashDetector();
      expect(d.reliability(at(0)), SpeedReliability.unavailable);
      d.addSpeed(0, at(1000));
      expect(d.reliability(at(0)), SpeedReliability.unavailable);
      d.addSpeed(null, at(2000));
      d.addSpeed(0, at(1500));
      expect(d.reliability(at(2000)), SpeedReliability.uncertain);
      expect(d.reliability(at(7000)), SpeedReliability.stale);
      d.addSpeed(-1, at(8000));
      expect(d.reliability(at(8000)), SpeedReliability.uncertain);
    },
  );
  test('quality screens discard placeholder speeds and inaccurate fixes', () {
    Position fix({
      bool measured = true,
      double error = 0.3,
      double accuracy = 5,
      bool mock = false,
    }) => Position(
      latitude: 10,
      longitude: 106,
      timestamp: t,
      altitude: 0,
      altitudeAccuracy: 0,
      accuracy: accuracy,
      heading: 0,
      headingAccuracy: 0,
      speed: 0,
      speedAccuracy: error,
      hasSpeed: measured,
      hasSpeedAccuracy: true,
      isMocked: mock,
    );
    expect(mountedSpeed(fix()), 0);
    for (final p in [
      fix(measured: false),
      fix(mock: true),
      fix(accuracy: 80),
      fix(error: 4),
    ]) {
      expect(mountedSpeed(p), isNull);
    }
  });
  test('sensor gaps and rest abort candidates and clear speed memory', () {
    final d = CrashDetector()
      ..addSpeed(40, at(-1000))
      ..addAcceleration(0, 0, 42, at(0));
    expect(d.isEvaluating, isTrue);
    d.addSpeed(0, at(1000));
    d.addAcceleration(0, 0, 9.81, at(1000));
    expect(d.addAcceleration(0, 0, 9.81, at(5000)), isNull);
    expect(d.isEvaluating, isFalse);
    d.enabled = false;
    d.addSpeed(40, at(5500));
    d.enabled = true;
    expect(d.reliability(at(6000)), SpeedReliability.unavailable);
  });
  test(
    'opt-in trace replays the same decision without location or wall clock',
    () {
      final d = CrashDetector();
      ride(d);
      expect(d.trace.hasSamples, isFalse);
      d.reset();
      d.trace.recording = true;
      final original = ride(d, fall: true, slideMs: 6000)!;
      final raw = d.trace.export(3.5, 'fall');
      expect(raw, isNot(contains('latitude')));
      expect(raw, isNot(contains('2026-12')));
      final copy = CrashTrace.replay(raw).single;
      expect(copy.evidence, original.evidence);
      expect(copy.risk, original.risk);
      expect(copy.kind, original.kind);
    },
  );

  test('closely spaced duplicate GPS stops cannot trigger automatic SOS', () {
    final d = CrashDetector()..addSpeed(40, at(-1000));
    CrashEvent? e;
    for (var ms = 0; ms <= 5000; ms += 20) {
      if (ms == 1000 || ms == 1020) d.addSpeed(0, at(ms));
      e ??= d.addAcceleration(0, 0, ms <= 20 ? 42 : 9.81, at(ms));
    }
    expect(e?.risk, CrashRisk.check);
  });

  group('persistent check-in', () {
    late DateTime clock;
    late SafetyAlertController alerts;
    late RoadMateApi api;
    late CrashIncident incident;
    CrashIncident create() => CrashIncident(
      alerts,
      clock: () => clock,
      onChanged: () {},
      onLog: (_) {},
    );
    setUp(() {
      SharedPreferences.setMockInitialValues({});
      clock = t;
      api = RoadMateApi(MockClient((_) async => throw StateError('offline')));
      alerts = SafetyAlertController(
        api: api,
        positionProvider: () async => null,
        batteryProvider: () async => null,
      );
      incident = create();
    });
    tearDown(() {
      incident.dispose();
      alerts.dispose();
      api.dispose();
    });
    test(
      'restores the original deadline and raises exactly one queued alert',
      () async {
        await incident.begin('trip', ride(CrashDetector())!);
        incident.dispose();
        clock = at(19000);
        incident = create();
        await incident.restore('trip');
        expect(incident.secondsLeft, 11);
        clock = at(31000);
        incident.checkDeadline();
        incident.checkDeadline();
        final id = alerts.clientId;
        await Future<void>.delayed(Duration.zero);
        expect(alerts.type, 'crash');
        expect(alerts.queued, isTrue);
        expect(alerts.clientId, id);
        final prefs = await SharedPreferences.getInstance();
        expect(
          jsonDecode(prefs.getString(alerts.storageKey)!)['tripId'],
          'trip',
        );
        expect(prefs.containsKey(CrashIncident.storageKey), isFalse);
      },
    );
    test(
      'an uncertain event expires without automatically raising SOS',
      () async {
        await incident.begin('trip', ride(CrashDetector(), single: true)!);
        clock = at(31000);
        incident.checkDeadline();
        expect(incident.active, isFalse);
        expect(alerts.active, isFalse);
      },
    );
    test('manual help can promote an uncertain event before expiry', () async {
      await incident.begin('trip', ride(CrashDetector(), single: true)!);
      await incident.requestHelp();
      expect(alerts.type, 'crash');
      expect(incident.active, isFalse);
    });
    test(
      'cancellation and switching trips cannot revive a pending incident',
      () async {
        await incident.begin('trip', ride(CrashDetector())!);
        await incident.dismiss();
        await incident.restore('trip');
        expect(incident.active, isFalse);
        await incident.begin('trip', ride(CrashDetector())!);
        incident.dispose();
        incident = create();
        clock = at(40000);
        await incident.restore('other');
        expect(alerts.active, isFalse);
        expect(incident.active, isFalse);
      },
    );
    test('synthetic countdown cannot raise or persist a real crash', () async {
      final prefs = await SharedPreferences.getInstance();
      await incident.begin('trip', ride(CrashDetector())!, simulate: true);
      expect(prefs.containsKey(CrashIncident.storageKey), isFalse);
      clock = at(31000);
      incident.checkDeadline();
      expect(alerts.active, isFalse);
      expect(incident.active, isFalse);
    });
    test('a reliable last position survives a restart and GPS loss', () async {
      final position = Position(
        latitude: 10,
        longitude: 106,
        timestamp: t,
        altitude: 0,
        altitudeAccuracy: 0,
        accuracy: 8,
        heading: 0,
        headingAccuracy: 0,
        speed: 0,
        speedAccuracy: 0,
      );
      expect(usableCrashLocation(position, at(61000)), isFalse);
      await incident.begin('trip', ride(CrashDetector())!, fallback: position);
      incident.dispose();
      incident = create();
      await incident.restore('trip');
      await incident.requestHelp();
      expect(alerts.locationAt, t);
      expect(alerts.locationAccuracy, 8);
      expect(alerts.lat, 10);
      expect(alerts.queued, isTrue);
    });
    for (final scenario in ['opt-in', 'opt-out', 'detached']) {
      test('group alert $scenario respects membership and consent', () async {
        final messages = <Map>[];
        final prefs = await SharedPreferences.getInstance();
        if (scenario != 'opt-out') {
          await prefs.setString('crash_group_trip', 'team');
        }
        final mock = RoadMateApi(
          MockClient((request) async {
            if (request.method == 'GET') {
              return http.Response(
                jsonEncode({
                  'status': 'active',
                  'groupId': scenario == 'detached' ? null : 'team',
                }),
                200,
              );
            }
            if (request.url.path.endsWith('/groups/team/messages')) {
              messages.add(jsonDecode(request.body) as Map);
            }
            return http.Response('{}', 200);
          }),
        );
        final queue = SafetyAlertController(
          api: mock,
          positionProvider: () async => null,
          batteryProvider: () async => null,
        );
        await queue.raise('trip', 'crash');
        await Future<void>.delayed(Duration.zero);
        expect(messages.length, scenario == 'opt-in' ? 1 : 0);
        if (messages.isNotEmpty) {
          expect(messages.single['clientId'], queue.clientId);
          expect(messages.single['lat'], isNull);
          expect(messages.single['lng'], isNull);
          expect(queue.groupNotified, isTrue);
        }
        expect(queue.queued, isTrue);
        queue.dispose();
        mock.dispose();
      });
    }
  });
}
