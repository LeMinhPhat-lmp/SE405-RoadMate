import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:geolocator/geolocator.dart';
import 'package:http/testing.dart';
import 'package:roadmate/main.dart';
import 'package:sensors_plus/sensors_plus.dart';

void main() {
  late StreamController<AccelerometerEvent> sensor;
  late DateTime at;
  late StreamController<Position> gps;

  setUp(() {
    sensor = StreamController.broadcast(sync: true);
    at = DateTime(2026);
    gps = StreamController.broadcast(sync: true);
  });

  tearDown(() => sensor.close());
  tearDown(() => gps.close());

  void sample(double g, {int ms = 100}) {
    at = at.add(Duration(milliseconds: ms));
    sensor.add(AccelerometerEvent(0, 0, g * 9.81, at));
  }

  Future<void> open(WidgetTester tester, {TripRuntime? runtime}) async {
    tester.view.physicalSize = const Size(360, 780);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    await tester.pumpWidget(
      MaterialApp(
        theme: RoadMateTheme.dark(),
        home: SensorMonitorPage(
          samples: sensor.stream,
          positions: gps.stream,
          runtime: runtime,
        ),
      ),
    );
    await tester.pumpAndSettle();
  }

  Future<void> tap(WidgetTester tester, String label) async {
    final button = find.text(label);
    await tester.ensureVisible(button);
    await tester.pumpAndSettle();
    await tester.tap(button);
    await tester.pumpAndSettle();
  }

  Future<void> arm(WidgetTester tester) async {
    sample(1);
    await tester.pump(const Duration(milliseconds: 100));
    await tap(tester, 'Bắt đầu thử');
  }

  testWidgets('requires actual samples, shows peak and waits for stillness', (
    tester,
  ) async {
    await open(tester);
    expect(find.text('Đang chờ cảm biến…'), findsOneWidget);
    await arm(tester);
    expect(find.text('Z  9.81'), findsOneWidget);
    for (var i = 0; i < 60; i++) {
      sample(1);
    }
    await tester.pump(const Duration(milliseconds: 100));
    expect(find.textContaining('Nhấc nhẹ'), findsOneWidget);
    sample(1.6);
    for (var i = 0; i < 49; i++) {
      sample(1);
    }
    await tester.pump(const Duration(milliseconds: 100));
    expect(find.textContaining('Giữ yên'), findsOneWidget);
    expect(find.text('Đỉnh  1.60 g'), findsOneWidget);
    sample(1);
    await tester.pump(const Duration(milliseconds: 100));
    expect(find.text('Phát hiện va chạm thử'), findsOneWidget);
    expect(SafetyAlarm.playing, isFalse);
    await tester.ensureVisible(find.byTooltip('Đặt lại số đo'));
    await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('Đặt lại số đo'));
    await tester.pump();
    expect(find.text('Phát hiện va chạm thử'), findsNothing);
    await tester.pumpWidget(const SizedBox());
    expect(sensor.hasListener, isFalse);
  });

  for (final moving in [true, false]) {
    testWidgets('rejects ${moving ? "continued speed" : "continued shaking"}', (
      tester,
    ) async {
      await open(tester);
      if (moving) await tap(tester, '40 → 40 km/h');
      await arm(tester);
      sample(1.6);
      for (var i = 0; i < 50; i++) {
        sample(moving || i.isEven ? 1 : 2);
      }
      await tester.pump(const Duration(milliseconds: 100));
      expect(find.text('Không đủ điều kiện va chạm'), findsOneWidget);
      expect(SafetyAlarm.playing, isFalse);
      await tester.pumpWidget(const SizedBox());
    });
  }

  testWidgets(
    'missing readings cancel evaluation and a sensor error can be retried',
    (tester) async {
      await open(tester);
      await arm(tester);
      sample(1.6);
      sample(1, ms: 5500);
      await tester.pump(const Duration(milliseconds: 100));
      expect(find.text('Bắt đầu thử'), findsOneWidget);
      sensor.addError(StateError('no sensor'));
      await tester.pump();
      expect(find.text('Không nhận được dữ liệu gia tốc'), findsOneWidget);
      await tap(tester, 'Thử lại');
      await arm(tester);
      await tap(tester, 'Hủy lần thử');
      await tester.pumpWidget(const SizedBox());
    },
  );

  testWidgets('does not run alongside a restored ride', (tester) async {
    final api = RoadMateApi(
      MockClient((_) async => throw StateError('no network')),
    );
    final ride = TripRuntime(api);
    await open(tester, runtime: ride);
    await arm(tester);
    ride.activeTripId = 'restored';
    ride.setSimulatedSpeed(null);
    await tester.pump();
    expect(find.textContaining('Chuyến đi đang được theo dõi'), findsOneWidget);
    expect(sensor.hasListener, isFalse);
    expect(ride.crashDetector.thresholdG, 3.5);
    await tester.pumpWidget(const SizedBox());
    ride.dispose();
    api.dispose();
  });
  void fix(double kmh, {bool measured = true, int offset = 0}) {
    gps.add(
      Position(
        latitude: 0,
        longitude: 0,
        timestamp: at.add(Duration(milliseconds: offset)),
        altitude: 0,
        altitudeAccuracy: 0,
        accuracy: 5,
        heading: 0,
        headingAccuracy: 0,
        speed: kmh / 3.6,
        speedAccuracy: 0.1,
        hasSpeed: measured,
      ),
    );
  }

  Future<void> walk(WidgetTester tester, {TripRuntime? runtime}) async {
    await open(tester, runtime: runtime);
    sample(1);
    await tester.pump(const Duration(milliseconds: 100));
    await tap(tester, 'Đi bộ · GPS');
    expect(gps.hasListener, isFalse);
    await tap(tester, 'Bắt đầu đi bộ');
    expect(gps.hasListener, isTrue);
  }

  testWidgets(
    'walk requires measured speed, impact, fresh stop and stillness without alerts',
    (tester) async {
      final api = RoadMateApi(
        MockClient((_) async => throw StateError('no network')),
      );
      final ride = TripRuntime(api);
      final events = <SafetyEvent>[];
      final sub = ride.events.listen(events.add);
      await walk(tester, runtime: ride);
      fix(5);
      sample(2);
      await tester.pump(const Duration(milliseconds: 100));
      expect(find.text('Đi bộ vượt 5 km/h'), findsOneWidget);
      fix(6);
      sample(1.2);
      await tester.pump(const Duration(milliseconds: 100));
      expect(find.textContaining('Dừng lại rồi'), findsOneWidget);
      sample(1.5);
      for (var i = 0; i < 49; i++) {
        sample(1);
        if (i == 35) fix(0.5);
      }
      await tester.pump(const Duration(milliseconds: 100));
      expect(find.textContaining('Giữ yên'), findsOneWidget);
      sample(1);
      await tester.pump(const Duration(milliseconds: 100));
      expect(find.text('Đủ 4 điều kiện · Không gửi SOS'), findsOneWidget);
      expect(find.textContaining('6.00 km/h'), findsOneWidget);
      expect(find.textContaining('0.50 km/h'), findsOneWidget);
      expect(find.byIcon(Icons.check_circle), findsNWidgets(4));
      expect(gps.hasListener, isFalse);
      expect(ride.crashDetector.minSpeedBeforeKmh, 15);
      expect(ride.crashDetector.thresholdG, 3.5);
      expect(ride.simulatedSpeedKmh, isNull);
      expect(events, isEmpty);
      expect(SafetyAlarm.playing, isFalse);
      await tester.pumpWidget(const SizedBox());
      unawaited(sub.cancel());
      ride.dispose();
      api.dispose();
    },
  );

  testWidgets(
    'walking forgets old speed and rejects a stop recorded before the lift',
    (tester) async {
      await walk(tester);
      fix(7);
      for (var i = 0; i < 105; i++) {
        sample(1);
        if (i % 10 == 9) fix(0);
      }
      sample(1.5);
      await tester.pump(const Duration(milliseconds: 100));
      expect(find.text('Đi bộ vượt 5 km/h'), findsOneWidget);
      fix(6);
      sample(1);
      fix(0);
      sample(1.5);
      for (var i = 0; i < 50; i++) {
        sample(1);
      }
      await tester.pump(const Duration(milliseconds: 100));
      expect(find.text('Thiếu tốc độ GPS mới sau chuyển động'), findsOneWidget);
      expect(gps.hasListener, isFalse);
      await tester.pumpWidget(const SizedBox());
    },
  );

  for (final scenario in ['missing', 'invalid', 'stale', 'moving']) {
    testWidgets('walking rejects $scenario stop data', (tester) async {
      await walk(tester);
      fix(7);
      sample(1.6);
      for (var i = 0; i < 50; i++) {
        sample(1);
        if (i == 5 && scenario == 'stale') fix(0);
        if (i == 38 && scenario == 'invalid') fix(0, measured: false);
        if (i == 38 && scenario == 'moving') fix(4);
      }
      await tester.pump(const Duration(milliseconds: 100));
      expect(
        find.text(
          scenario == 'moving'
              ? 'Không đủ điều kiện va chạm'
              : 'Thiếu tốc độ GPS mới sau chuyển động',
        ),
        findsOneWidget,
      );
      expect(gps.hasListener, isFalse);
      await tap(tester, 'Thử lại');
      expect(gps.hasListener, isTrue);
      sample(1.5);
      await tester.pump(const Duration(milliseconds: 100));
      expect(find.textContaining('Chờ tín hiệu'), findsOneWidget);
      await tap(tester, 'Hủy lần thử');
      expect(gps.hasListener, isFalse);
      await tester.pumpWidget(const SizedBox());
    });
  }

  testWidgets(
    'GPS errors are local and threshold changes apply only to a new trial',
    (tester) async {
      await walk(tester);
      gps.addError(StateError('GPS disabled'));
      await tester.pump();
      expect(find.text('GPS disabled'), findsOneWidget);
      expect(gps.hasListener, isFalse);
      await tap(tester, 'Đổi ngưỡng thử');
      final sliders = find.byType(Slider);
      tester.widget<Slider>(sliders.first).onChanged!(3);
      tester.widget<Slider>(sliders.last).onChanged!(1.8);
      await tester.pump();
      expect(find.text('Ngưỡng gia tốc ≥ 1.8 g'), findsOneWidget);
      await tap(tester, 'Bắt đầu đi bộ');
      fix(4);
      sample(1.6);
      await tester.pump(const Duration(milliseconds: 100));
      expect(find.textContaining('Dừng lại rồi'), findsOneWidget);
      sample(1.9);
      await tester.pump(const Duration(milliseconds: 100));
      expect(find.textContaining('Giữ yên'), findsOneWidget);
      await tester.pumpWidget(const SizedBox());
      expect(gps.hasListener, isFalse);
    },
  );
}
