import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:roadmate/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

class _EmptyBackend extends http.BaseClient {
  @override
  Future<http.StreamedResponse> send(http.BaseRequest request) async =>
      http.StreamedResponse(
        Stream.value(utf8.encode('{}')),
        200,
        request: request,
      );
}

void main() {
  setUp(() => SharedPreferences.setMockInitialValues({}));

  testWidgets('navigation chips fit a narrow phone while resting', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(1080, 2340);
    tester.view.devicePixelRatio = 3; // 360 x 780, like a Pixel 5
    addTearDown(tester.view.reset);
    final api = RoadMateApi(_EmptyBackend(), baseUrl: 'http://x/api/v1');
    final runtime = TripRuntime(api);
    runtime.idleDetector.restUntil = DateTime.now().add(
      const Duration(minutes: 30),
    );

    await tester.pumpWidget(
      MaterialApp(
        home: NavigationPage(api: api, runtime: runtime),
      ),
    );
    await tester.pump();

    expect(find.text('Chia sẻ link theo dõi'), findsOneWidget);
    expect(find.text('Thời tiết'), findsOneWidget);
    expect(find.text('Đang nghỉ'), findsOneWidget);
    // A RenderFlex overflow would fail this test.
    await tester.pumpWidget(const SizedBox());
  });
}
