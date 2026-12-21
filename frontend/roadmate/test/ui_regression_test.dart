import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:roadmate/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

/// Fake backend: one finished trip, no contacts.
class _FakeBackend extends http.BaseClient {
  final paths = <String>[];

  static final trip = {
    'id': 't1',
    'title': 'Đầm Sen → Suối tiên',
    'status': 'finished',
    'originName': 'Đầm Sen',
    'destName': 'Suối tiên',
    'distanceKm': 44.3,
    'startTime': '2026-12-11T10:00:00Z',
    'endTime': '2026-12-11T11:37:00Z',
    'createdAt': '2026-12-11T09:00:00Z',
  };

  static final fullTrip = {
    ...trip,
    'origin': {'name': 'Đầm Sen', 'lat': 10.768, 'lng': 106.641},
    'destination': {'name': 'Suối tiên', 'lat': 10.866, 'lng': 106.803},
    'waypoints': <Object>[],
    'plannedPolyline': null,
  };

  @override
  Future<http.StreamedResponse> send(http.BaseRequest request) async {
    final path = request.url.path;
    paths.add(path);
    Object body = <String, Object>{};
    if (path.endsWith('/trips')) body = [trip];
    if (path.endsWith('/emergency-contacts')) body = <Object>[];
    if (path.endsWith('/groups')) body = <Object>[];
    if (path.endsWith('/memories')) body = <Object>[];
    if (path.endsWith('/me')) body = {'name': 'Minh Khang', 'idleMinutes': 15};
    if (path.endsWith('/summary')) {
      body = {
        'trip': fullTrip,
        'stats': {
          'distanceKm': 0,
          'movingMin': 0,
          'restMin': 0,
          'stopCount': 0,
          'maxSpeed': 0,
          'avgSpeed': 0,
          'maxAltitude': 35,
          'alertCount': 0,
        },
      };
    }
    return http.StreamedResponse(
      Stream.value(utf8.encode(jsonEncode(body))),
      200,
      request: request,
    );
  }
}

int count(List<String> paths, String suffix) =>
    paths.where((p) => p.endsWith(suffix)).length;

void main() {
  setUp(() => SharedPreferences.setMockInitialValues({}));

  testWidgets('each tab shows its own page and reloads when reopened', (
    tester,
  ) async {
    final backend = _FakeBackend();
    await tester.pumpWidget(
      RoadMateApp(api: RoadMateApi(backend, baseUrl: 'http://x/api/v1')),
    );
    await tester.pumpAndSettle();

    Future<void> openTab(String label) async {
      await tester.tap(
        find.descendant(
          of: find.byType(NavigationBar),
          matching: find.text(label),
        ),
      );
      await tester.pumpAndSettle();
    }

    final tripsBefore = count(backend.paths, '/trips');
    await openTab('Chuyến đi');
    expect(find.text('Chuyến đi của bạn'), findsOneWidget);
    expect(count(backend.paths, '/trips'), greaterThan(tripsBefore));

    await openTab('Nhật ký');
    expect(find.text('Chuyến đã đi'.toUpperCase()), findsOneWidget);

    await openTab('Nhóm');
    expect(find.text('Đi nhóm'), findsOneWidget);
    expect(find.text('Nhật ký'), findsOneWidget, reason: 'only the tab label');

    await openTab('Tôi');
    expect(find.text('Minh Khang'), findsWidgets);
    expect(find.text('AN TOÀN'), findsOneWidget);
  });

  testWidgets('trip summary has no overflow on a narrow phone', (tester) async {
    tester.view.physicalSize = const Size(1080, 2340);
    tester.view.devicePixelRatio = 3; // 360 x 780 logical, like a Pixel 5
    addTearDown(tester.view.reset);
    await tester.pumpWidget(
      MaterialApp(
        theme: RoadMateTheme.dark(),
        home: TripSummaryPage(
          api: RoadMateApi(_FakeBackend(), baseUrl: 'http://x/api/v1'),
          tripId: 't1',
        ),
      ),
    );
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 100));
    expect(find.text('Hoàn thành chuyến đi!'), findsOneWidget);
    expect(find.text('Tổng quãng đường'), findsOneWidget);
    // An overflow would be reported as a test failure.
  });

  testWidgets('trip name field is not hidden under the app bar', (
    tester,
  ) async {
    await tester.pumpWidget(
      MaterialApp(
        home: TripSafetyPage(
          api: RoadMateApi(_FakeBackend(), baseUrl: 'http://x/api/v1'),
          runtime: TripRuntime(
            RoadMateApi(_FakeBackend(), baseUrl: 'http://x/api/v1'),
          ),
          draft: const TripDraft(
            origin: {'name': 'Đầm Sen', 'lat': 10.768, 'lng': 106.641},
            destination: {'name': 'Suối tiên', 'lat': 10.866, 'lng': 106.803},
            waypoints: [],
            route: {'distanceKm': 44.3, 'etaMinutes': 138},
            avoidHighway: false,
            avoidToll: false,
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();
    final appBarBottom = tester.getBottomLeft(find.byType(AppBar)).dy;
    final fieldTop = tester.getTopLeft(find.byType(TextField).first).dy;
    expect(fieldTop, greaterThanOrEqualTo(appBarBottom + 8));
  });
}
