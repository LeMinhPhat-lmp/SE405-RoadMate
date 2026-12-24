import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/testing.dart';
import 'package:roadmate/main.dart';
import 'package:sensors_plus/sensors_plus.dart';

void main() {
  late StreamController<AccelerometerEvent> sensor;
  late DateTime at;

  setUp(() {
    sensor = StreamController.broadcast(sync: true);
    at = DateTime(2026);
  });

  tearDown(() => sensor.close());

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
        home: SensorMonitorPage(samples: sensor.stream, runtime: runtime),
      ),
    );
    await tester.pumpAndSettle();
  }

  Future<void> tap(WidgetTester tester, String label) async {
    final button = find.text(label);
    await tester.ensureVisible(button);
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
}
