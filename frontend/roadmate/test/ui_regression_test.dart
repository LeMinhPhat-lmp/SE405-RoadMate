import 'dart:async';
import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:geolocator/geolocator.dart';
import 'package:latlong2/latlong.dart';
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
    if (path.endsWith('/trips/paged')) {
      body = {
        'items': [trip],
        'hasMore': false,
      };
    }
    if (path.endsWith('/trips')) body = [trip];
    if (path.endsWith('/feed/trips')) body = {'items': [], 'hasMore': false};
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

class _PlannerGps extends GeolocatorPlatform {
  _PlannerGps({this.wait});
  final Future<void>? wait;

  @override
  Future<Position?> getLastKnownPosition({
    bool forceLocationManager = false,
  }) async => null;

  @override
  Future<bool> isLocationServiceEnabled() async => true;
  @override
  Future<LocationPermission> checkPermission() async =>
      LocationPermission.whileInUse;
  @override
  Future<Position> getCurrentPosition({
    LocationSettings? locationSettings,
  }) async {
    await wait;
    return Position(
      latitude: 11,
      longitude: 107,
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
}

Future<MapController> _openPlanner(
  WidgetTester tester, {
  Future<void>? wait,
}) async {
  final previous = GeolocatorPlatform.instance;
  GeolocatorPlatform.instance = _PlannerGps(wait: wait);
  addTearDown(() => GeolocatorPlatform.instance = previous);
  final api = RoadMateApi(_FakeBackend());
  final runtime = TripRuntime(api);
  addTearDown(runtime.dispose);
  await tester.pumpWidget(
    MaterialApp(
      home: TripPlannerPage(api: api, runtime: runtime),
    ),
  );
  return tester.widget<RoadMap>(find.byType(RoadMap)).controller!;
}

void main() {
  testWidgets('planner centers on GPS and can recenter after panning', (
    tester,
  ) async {
    final controller = await _openPlanner(tester);
    expect(find.byType(TileLayer), findsNothing);
    expect(find.text('Đang tải bản đồ…'), findsOneWidget);
    await tester.pump();
    expect(find.byType(TileLayer), findsOneWidget);
    expect(controller.camera.zoom, 16);
    expect(controller.camera.center.latitude, closeTo(11, 0.00001));
    controller.move(const LatLng(12, 108), 12);
    await tester.tap(find.byTooltip('Về vị trí hiện tại'));
    await tester.pumpAndSettle();
    expect(controller.camera.center.longitude, closeTo(107, 0.00001));
    expect(controller.camera.zoom, 16);
    controller.move(const LatLng(12, 108), 12);
    await tester.tap(find.text('Điểm đi'));
    await tester.pumpAndSettle();
    await tester.tap(find.widgetWithText(ActionChip, 'Vị trí hiện tại'));
    await tester.pumpAndSettle();
    expect(controller.camera.center.latitude, closeTo(11, 0.00001));
    expect(controller.camera.zoom, 16);
    await tester.pumpWidget(const SizedBox());
  });

  testWidgets('slow GPS leaves the map usable and respects a manual pan', (
    tester,
  ) async {
    final fix = Completer<void>();
    final controller = await _openPlanner(tester, wait: fix.future);
    await tester.pump(const Duration(milliseconds: 400));
    expect(find.byType(TileLayer), findsOneWidget);
    expect(controller.camera.center, defaultMapCenter);
    await tester.drag(find.byType(FlutterMap), const Offset(60, 0));
    await tester.pumpAndSettle();
    final panned = controller.camera.center;
    expect(panned, isNot(defaultMapCenter));
    fix.complete();
    await tester.pump();
    await tester.pump();
    expect(controller.camera.center, panned);
    expect(
      tester.widget<RoadMap>(find.byType(RoadMap)).current,
      const LatLng(11, 107),
    );
    await tester.pumpWidget(const SizedBox());
  });

  testWidgets('planner retries stalled tiles without moving the camera', (
    tester,
  ) async {
    final controller = await _openPlanner(tester);
    await tester.pump();
    final layer = tester.widget<TileLayer>(find.byType(TileLayer));
    await tester.pump(const Duration(seconds: 9));
    await tester.tap(find.text('Tải chậm · Thử lại'));
    await tester.pump();
    expect(
      tester.widget<TileLayer>(find.byType(TileLayer)),
      isNot(same(layer)),
    );
    expect(find.text('Đang tải bản đồ…'), findsOneWidget);
    expect(controller.camera.center, const LatLng(11, 107));
    expect(controller.camera.zoom, 16);
    await tester.pumpWidget(const SizedBox());
  });

  testWidgets('planner clears the retry prompt when tiles recover', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(360, 780);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final image = await tester.runAsync(() => createTestImage());
    final controller = await _openPlanner(tester);
    await tester.pump();
    final layer = tester.widget<TileLayer>(find.byType(TileLayer));

    // Control the center tile through Flutter's image cache without network I/O.
    const target = LatLng(12, 108);
    final pixel = controller.camera.projectAtZoom(target, 16);
    final key = layer.tileProvider.getImageWithCancelLoadingSupport(
      TileCoordinates(pixel.dx ~/ 256, pixel.dy ~/ 256, 16),
      layer,
      Completer<void>().future,
    );
    final first = Completer<ImageInfo>();
    imageCache.putIfAbsent(
      key,
      () => OneFrameImageStreamCompleter(first.future),
    );
    controller.move(target, 16);
    await tester.pump();
    imageCache.evict(key);
    first.completeError(Exception('Offline'));
    await tester.pump();
    await tester.pump();
    final retry = find.text('Lỗi tải bản đồ · Thử lại');
    expect(retry.hitTestable(), findsOneWidget);
    expect(find.byTooltip('Về vị trí hiện tại').hitTestable(), findsOneWidget);

    imageCache.putIfAbsent(
      key,
      () =>
          OneFrameImageStreamCompleter(Future.value(ImageInfo(image: image!))),
    );
    await tester.tap(retry);
    await tester.pumpAndSettle();
    expect(controller.camera.center, target);
    expect(retry, findsNothing);
    expect(find.text('Đang tải bản đồ…'), findsNothing);
    expect(find.byIcon(Icons.refresh), findsNothing);
    await tester.pumpWidget(const SizedBox());
  });

  setUp(() => SharedPreferences.setMockInitialValues({}));

  testWidgets('the map picker keeps the selected point through a tile retry', (
    tester,
  ) async {
    await _openPlanner(tester);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Điểm đến'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Chọn trên bản đồ'));
    await tester.pumpAndSettle();
    await tester.drag(find.byType(FlutterMap), const Offset(80, 0));
    await tester.pumpAndSettle();
    final center = MapCamera.of(tester.element(find.byType(TileLayer))).center;
    expect(center, isNot(defaultMapCenter));
    await tester.pump(const Duration(seconds: 9));
    await tester.tap(find.text('Tải chậm · Thử lại'));
    await tester.pumpAndSettle();
    expect(MapCamera.of(tester.element(find.byType(TileLayer))).center, center);
    await tester.tap(find.text('Chọn điểm này'));
    await tester.pumpAndSettle();
    expect(tester.widget<RoadMap>(find.byType(RoadMap)).stops.last, center);
    await tester.pumpWidget(const SizedBox());
  });

  testWidgets(
    'route preview fits before loading tiles and keeps its fit on retry',
    (tester) async {
      final controller = MapController();
      addTearDown(controller.dispose);
      await tester.pumpWidget(
        MaterialApp(
          theme: RoadMateTheme.dark(),
          home: Scaffold(
            body: SizedBox(
              width: 320,
              height: 180,
              child: RoadMap(
                controller: controller,
                interactive: false,
                stops: const [LatLng(10, 106), LatLng(11, 107)],
              ),
            ),
          ),
        ),
      );
      expect(find.byType(TileLayer), findsNothing);
      expect(find.text('Đang tải bản đồ…'), findsOneWidget);
      await tester.pump();
      final fitted = controller.camera;
      expect(fitted.zoom, lessThan(13));
      expect(find.byType(TileLayer), findsOneWidget);
      await tester.pump(const Duration(seconds: 9));
      await tester.tap(find.text('Tải chậm · Thử lại'));
      await tester.pump();
      expect(controller.camera, fitted);
      expect(find.byType(MapPin), findsNWidgets(2));
      await tester.pumpWidget(const SizedBox());
    },
  );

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

    final bar = tester.widget<NavigationBar>(find.byType(NavigationBar));
    expect(bar.destinations, hasLength(5));
    await openTab('Tạo');
    for (final label in ['Lập chuyến mới', 'Tạo nhóm', 'Chia sẻ chuyến đi']) {
      expect(find.text(label), findsOneWidget);
    }
    Navigator.pop(tester.element(find.text('Tạo nhóm')));
    await tester.pumpAndSettle();
    final tripsBefore = count(backend.paths, '/trips/paged');
    await tester.tap(find.text('Chuyến đi'));
    await tester.pumpAndSettle();
    expect(find.text('Chuyến đi của bạn'), findsOneWidget);
    expect(count(backend.paths, '/trips/paged'), greaterThan(tripsBefore));
    expect(find.textContaining('Nhấn +'), findsOneWidget);
    await tester.pageBack();
    await tester.pumpAndSettle();
    await openTab('Tôi');
    await tester.tap(find.text('Nhật ký'));
    await tester.pumpAndSettle();
    expect(find.text('Đầm Sen → Suối tiên'), findsOneWidget);
    expect(find.text('Chuyến đã đi'.toUpperCase()), findsOneWidget);
    await tester.pageBack();
    await tester.pumpAndSettle();
    await openTab('Nhóm');
    expect(find.text('Đi nhóm'), findsOneWidget);
    expect(find.text('Nhật ký'), findsNothing);

    await openTab('Tôi');
    expect(find.text('Minh Khang'), findsWidgets);
    expect(find.text('AN TOÀN'), findsOneWidget);
    final feedBefore = count(backend.paths, '/feed/trips');
    await openTab('Khám phá');
    expect(find.text('Cộng đồng'), findsOneWidget);
    expect(count(backend.paths, '/feed/trips'), feedBefore + 1);
  });

  testWidgets(
    'dark compact and tablet navigation keep the current page when resized',
    (tester) async {
      tester.view.physicalSize = const Size(320, 720);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.reset);
      await tester.pumpWidget(
        MaterialApp(
          theme: RoadMateTheme.dark(),
          home: Shell(
            api: RoadMateApi(_FakeBackend(), baseUrl: 'http://x/api/v1'),
          ),
        ),
      );
      await tester.pumpAndSettle();
      expect(find.text('SOS'), findsOneWidget);
      final bar = tester.widget<NavigationBar>(find.byType(NavigationBar));
      expect((bar.destinations.last as NavigationDestination).label, 'Tôi');
      await tester.tap(find.byTooltip('Hồ sơ của tôi'));
      await tester.pumpAndSettle();
      expect(find.text('AN TOÀN'), findsOneWidget);
      await tester.tap(find.byIcon(Icons.book_outlined));
      await tester.pumpAndSettle();
      expect(find.text('CHUYẾN ĐÃ ĐI'), findsOneWidget);
      tester.view.physicalSize = const Size(1024, 768);
      await tester.pumpAndSettle();
      expect(find.text('CHUYẾN ĐÃ ĐI'), findsOneWidget);
      await tester.pageBack();
      await tester.pumpAndSettle();
      expect(find.byType(NavigationRail), findsOneWidget);
      final rail = tester.widget<NavigationRail>(find.byType(NavigationRail));
      expect((rail.destinations.last.label as Text).data, 'Tôi');
      expect(find.byType(NavigationBar), findsNothing);
      expect(find.text('AN TOÀN'), findsOneWidget);
      await tester.tap(find.text('Khám phá'));
      await tester.pumpAndSettle();
      expect(find.text('Cộng đồng'), findsOneWidget);
    },
  );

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

  testWidgets('rider faces forward in follow mode and east on north-up map', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(360, 740);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    const channel =
        'dev.flutter.pigeon.wakelock_plus_platform_interface.WakelockPlusApi.toggle';
    tester.binding.defaultBinaryMessenger.setMockMessageHandler(
      channel,
      (_) async => const StandardMessageCodec().encodeMessage([null]),
    );
    final api = RoadMateApi(_FakeBackend());
    final runtime = _RidingRuntime(api)..activeTripId = 't1';
    runtime.guidance.setRoute(const [LatLng(10, 106), LatLng(10, 106.01)]);
    runtime.rideTo(0);
    await tester.pumpWidget(
      MaterialApp(
        home: NavigationPage(api: api, runtime: runtime),
      ),
    );
    await tester.pump();
    await tester.pump(const Duration(seconds: 1));
    final controller = tester
        .widget<FlutterMap>(find.byType(FlutterMap))
        .mapController!;
    expect(find.text('Đang tải bản đồ…'), findsOneWidget);
    await tester.pump(const Duration(seconds: 9));
    final retry = find.text('Tải chậm · Thử lại');
    expect(retry.hitTestable(), findsOneWidget);
    expect(find.text('SOS').hitTestable(), findsOneWidget);
    expect(find.byTooltip('Phóng to').hitTestable(), findsOneWidget);
    final beforeRetry = controller.camera;
    await tester.tap(retry);
    await tester.pump();
    expect(controller.camera, beforeRetry);
    final arrow = find.byKey(const ValueKey('rider-arrow'));
    double screenDirection() {
      final box = tester.renderObject<RenderBox>(
        find.descendant(of: arrow, matching: find.byType(Icon)),
      );
      return (box.localToGlobal(const Offset(15, 0)) -
              box.localToGlobal(const Offset(15, 15)))
          .direction;
    }

    expect(controller.camera.rotation, closeTo(-90, .01));
    expect(screenDirection(), closeTo(-1.5708, .01));
    expect(
      tester.getCenter(arrow).dy,
      greaterThan(tester.getCenter(find.byType(FlutterMap)).dy),
    );
    final before = controller.camera.center;
    runtime.rideTo(1);
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 450));
    final halfway = controller.camera.center;
    await tester.pump(const Duration(milliseconds: 600));
    expect(halfway.longitude, greaterThan(before.longitude));
    expect(halfway.longitude, lessThan(controller.camera.center.longitude));
    await tester.tap(find.byTooltip('Hướng Bắc lên trên'));
    await tester.pump();
    await tester.pump(const Duration(seconds: 1));
    expect(controller.camera.rotation, closeTo(0, .01));
    expect(screenDirection(), closeTo(0, .01));
    await tester.drag(find.byType(FlutterMap), const Offset(65, 40));
    await tester.pump();
    await tester.pump(const Duration(seconds: 1));
    expect(find.text('Định tâm'), findsOneWidget);
    final manualCenter = controller.camera.center;
    runtime.rideTo(2);
    await tester.pump();
    await tester.pump(const Duration(seconds: 1));
    expect(controller.camera.center, manualCenter);
    await tester.tap(find.byTooltip('Toàn tuyến'));
    await tester.pump();
    await tester.pump(const Duration(seconds: 1));
    expect(find.text('Định tâm'), findsOneWidget);
    await tester.tap(find.text('Định tâm'));
    await tester.pump();
    await tester.pump(const Duration(seconds: 1));
    expect(controller.camera.rotation, closeTo(-90, .01));
    await tester.tap(find.byTooltip('Thêm'));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 500));
    for (final action in [
      'Ghi chú',
      'Đi nhóm',
      'Thời tiết',
      'Tiện ích',
      'Nghỉ chân',
      'RoadMate AI',
    ]) {
      expect(find.text(action), findsOneWidget);
    }
    await tester.tap(find.text('RoadMate AI'));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 500));
    await tester.pump(const Duration(milliseconds: 500));
    expect(
      tester.widget<AssistantPage>(find.byType(AssistantPage)).tripId,
      't1',
    );
    await tester.pageBack();
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 500));
    await tester.tap(find.byTooltip('Thêm'));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 500));
    await tester.tap(find.text('Đêm'));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 500));
    tester.view.physicalSize = const Size(740, 360);
    await tester.pump();
    expect(find.text('SOS'), findsOneWidget);
    await tester.pumpWidget(const SizedBox());
    runtime.dispose();
    tester.binding.defaultBinaryMessenger.setMockMessageHandler(channel, null);
  });
}

class _RidingRuntime extends TripRuntime {
  _RidingRuntime(super.api);
  @override
  bool get isTracking => true;
  void rideTo(int index) {
    guidance.update(
      Position(
        latitude: 10,
        longitude: 106 + index * .0001,
        timestamp: DateTime.utc(2026, 1, 1, 0, 0, index),
        accuracy: 5,
        altitude: 0,
        altitudeAccuracy: 0,
        heading: 90,
        headingAccuracy: 2,
        speed: 10,
        speedAccuracy: 1,
      ),
      36,
    );
    notifyListeners();
  }
}
