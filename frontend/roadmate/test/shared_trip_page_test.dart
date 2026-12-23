import 'dart:async';
import 'dart:convert';

import 'package:flutter/foundation.dart' show kIsWeb;
import 'package:flutter/material.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:latlong2/latlong.dart';
import 'package:roadmate/main.dart';

class _TrackingClient extends http.BaseClient {
  int requestCount = 0;
  bool failRoute = false;
  double latitude = 10.1;
  Completer<void>? waitForRoute;
  String? polyline;

  @override
  Future<http.StreamedResponse> send(http.BaseRequest request) async {
    requestCount++;
    if (failRoute && request.url.path.endsWith('/route')) {
      return http.StreamedResponse(const Stream.empty(), 503, request: request);
    }
    final route = request.url.path.endsWith('/route');
    if (route && waitForRoute != null) await waitForRoute!.future;
    final body = route
        ? {'plannedPolyline': polyline, 'points': []}
        : {
            'ownerName': 'R. Rider',
            'title': 'Evening ride',
            'status': 'active',
            'destination': {'name': 'Home', 'lat': 10.2, 'lng': 106.2},
            'live': {
              'lat': latitude,
              'lng': 106.1,
              'speed': 5.5,
              'battery': 80,
              'networkOk': true,
              'updatedAt': '2026-03-08T10:00:00Z',
            },
            'openAlerts': [
              {
                'type': 'lostSignal',
                'status': 'sent',
                'lat': 10.1,
                'lng': 106.1,
                'createdAt': '2026-03-08T10:00:00Z',
              },
            ],
          };
    return http.StreamedResponse(
      Stream.value(utf8.encode(jsonEncode(body))),
      200,
      request: request,
    );
  }
}

void main() {
  group("Private contact links", _ackTests);
  test('extracts a token from the direct tracking route', () {
    expect(
      trackingTokenFromUri(
        Uri.parse(
          'https://roadmate.app/track/ABCDEF0123456789ABCDEF0123456789',
        ),
      ),
      'abcdef0123456789abcdef0123456789',
    );
    expect(
      trackingTokenFromUri(
        Uri.parse(
          'https://roadmate.app/other/track/abcdef0123456789abcdef0123456789',
        ),
      ),
      isNull,
    );
    expect(
      trackingTokenFromUri(Uri.parse('https://roadmate.app/track/not-a-token')),
      isNull,
    );
  });

  test('extracts a tracking token from a shared URL', () {
    expect(
      extractTrackingToken(
        'https://roadmate.app/track/abcdef0123456789abcdef0123456789',
      ),
      'abcdef0123456789abcdef0123456789',
    );
  });

  test('accepts a raw tracking token', () {
    expect(
      extractTrackingToken('ABCDEF0123456789ABCDEF0123456789'),
      'abcdef0123456789abcdef0123456789',
    );
  });

  test('rejects links without a valid tracking token', () {
    expect(
      () => extractTrackingToken('https://roadmate.app/trips/123'),
      throwsFormatException,
    );
  });

  testWidgets('renders live trip details from a pasted tracking link', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(1000, 1800);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final client = _TrackingClient();
    final api = RoadMateApi(client, baseUrl: 'http://localhost:5000/api/v1');
    await tester.pumpWidget(MaterialApp(home: SharedTripPage(api: api)));

    await tester.enterText(
      find.byType(TextField),
      'https://roadmate.app/track/abcdef0123456789abcdef0123456789',
    );
    await tester.tap(find.text('Mở chuyến được chia sẻ'));
    await tester.pump();
    await tester.pumpAndSettle();

    expect(find.text('Evening ride'), findsOneWidget);
    expect(
      find.text('© OpenStreetMap contributors').hitTestable(),
      findsOneWidget,
    );
    final tiles = tester.widget<TileLayer>(find.byType(TileLayer));
    expect(tiles.panBuffer, 0);
    expect(
      tiles.tileProvider.headers['User-Agent'],
      kIsWeb ? isNull : startsWith('RoadMate '),
    );
    expect(tiles.tileProvider.headers.containsKey('Referer'), isFalse);
    expect(find.text('Pin: 80%'), findsOneWidget);
    expect(find.text('Có sóng'), findsOneWidget);
    expect(find.text('Mất tín hiệu'), findsOneWidget);
    expect(client.requestCount, 2);

    await tester.pump(const Duration(seconds: 9));
    expect(client.requestCount, 2);
    await tester.pump(const Duration(seconds: 1));
    await tester.pumpAndSettle();
    expect(client.requestCount, 4);

    await tester.pumpWidget(const SizedBox.shrink());
    api.dispose();
  });

  testWidgets('loads trip details automatically from a direct tracking URL', (
    tester,
  ) async {
    final client = _TrackingClient();
    final api = RoadMateApi(client, baseUrl: 'http://localhost:5000/api/v1');
    await tester.pumpWidget(
      MaterialApp(
        home: SharedTripPage(
          api: api,
          initialToken: 'abcdef0123456789abcdef0123456789',
        ),
      ),
    );
    await tester.pump();
    await tester.pumpAndSettle();

    expect(find.text('Evening ride'), findsOneWidget);
    expect(client.requestCount, 2);

    await tester.pumpWidget(const SizedBox.shrink());
    api.dispose();
  });
  testWidgets(
    'direct link stays on rider when a late route arrives and preserves manual camera',
    (tester) async {
      tester.view.physicalSize = const Size(360, 740);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.reset);
      final client = _TrackingClient()
        ..waitForRoute = Completer<void>()
        ..polyline = r'_p~iF~ps|U_ulLnnqC_mqNvxq`@';
      final api = RoadMateApi(client);
      await tester.pumpWidget(
        MaterialApp(
          home: SharedTripPage(
            api: api,
            initialToken: 'abcdef0123456789abcdef0123456789',
          ),
        ),
      );
      await tester.pump();
      await tester.pumpAndSettle();
      final map = find.byType(FlutterMap);
      final controller = tester.widget<FlutterMap>(map).mapController!;
      expect(controller.camera.center, const LatLng(10.1, 106.1));
      expect(controller.camera.zoom, 16);
      expect(tester.getSize(map).height, greaterThan(360));
      client.waitForRoute!.complete();
      await tester.pumpAndSettle();
      expect(tester.widget<FlutterMap>(map).mapController, same(controller));
      expect(controller.camera.zoom, 16);
      expect(controller.camera.center, const LatLng(10.1, 106.1));

      await tester.drag(map, const Offset(0, -75));
      await tester.pumpAndSettle();
      expect(find.text('Về vị trí'), findsOneWidget);
      final manual = controller.camera.center;
      expect(manual.latitude, isNot(closeTo(10.1, .0001)));
      await tester.tap(find.byTooltip('Phóng to'));
      await tester.pumpAndSettle();
      expect(controller.camera.zoom, 17);
      client.latitude = 10.11;
      await tester.pump(const Duration(seconds: 10));
      await tester.pumpAndSettle();
      expect(client.requestCount, 4);
      expect(controller.camera.center, manual);
      expect(controller.camera.zoom, 17);
      final retry = find.text('Tải chậm · Thử lại');
      expect(retry.hitTestable(), findsOneWidget);
      expect(find.text('Toàn tuyến').hitTestable(), findsOneWidget);
      expect(find.text('Về vị trí').hitTestable(), findsOneWidget);
      await tester.tap(retry);
      await tester.pumpAndSettle();
      expect(controller.camera.center, manual);
      expect(controller.camera.zoom, 17);
      expect(client.requestCount, 4);

      await tester.tap(find.byTooltip('Thu nhỏ'));
      await tester.pumpAndSettle();
      expect(controller.camera.zoom, 16);
      await tester.tap(find.text('Toàn tuyến'));
      await tester.pumpAndSettle();
      expect(controller.camera.zoom, lessThan(16));
      expect(controller.camera.zoom, greaterThanOrEqualTo(4));
      await tester.tap(find.text('Về vị trí'));
      await tester.pumpAndSettle();
      expect(controller.camera.center, const LatLng(10.11, 106.1));
      expect(controller.camera.zoom, 16);
      client.latitude = 10.12;
      await tester.pump(const Duration(seconds: 10));
      await tester.pumpAndSettle();
      expect(controller.camera.center, const LatLng(10.12, 106.1));
      expect(controller.camera.zoom, 16);

      final center = tester.getCenter(map);
      final first = await tester.startGesture(center - const Offset(28, 0));
      final second = await tester.startGesture(center + const Offset(28, 0));
      await tester.pump();
      for (var i = 0; i < 6; i++) {
        await first.moveBy(const Offset(-10, 0));
        await second.moveBy(const Offset(10, 0));
        await tester.pump(const Duration(milliseconds: 30));
      }
      await first.up();
      await second.up();
      await tester.pumpAndSettle();
      expect(controller.camera.zoom, greaterThan(16));
      expect(find.text('Về vị trí'), findsOneWidget);

      tester.view.physicalSize = const Size(740, 360);
      await tester.pumpAndSettle();
      expect(tester.widget<FlutterMap>(map).mapController, same(controller));
      expect(controller.camera.zoom, greaterThan(16));
      expect(tester.takeException(), isNull);
      await tester.pumpWidget(const SizedBox.shrink());
      api.dispose();
    },
  );

  testWidgets('route outage keeps live alerts and clearing cancels refresh', (
    tester,
  ) async {
    final client = _TrackingClient()..failRoute = true;
    final api = RoadMateApi(client);
    await tester.pumpWidget(
      MaterialApp(
        home: SharedTripPage(
          api: api,
          initialToken: 'abcdef0123456789abcdef0123456789',
        ),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.text('Mất tín hiệu'), findsOneWidget);
    expect(find.text('Chưa cập nhật được đường đi.'), findsOneWidget);
    await tester.tap(find.byTooltip('Xoá link'));
    await tester.pump(const Duration(seconds: 12));
    expect(client.requestCount, 2);
    expect(find.text('Evening ride'), findsNothing);
    expect(find.byType(TextField), findsOneWidget);
    await tester.pumpWidget(const SizedBox());
    api.dispose();
  });
}

void _ackTests() {
  const token = '1234567890abcdef1234567890abcdef';
  final link = Uri.parse('https://se405-roadmate.web.app/ack/$token');
  test('tracking and contact URLs are distinct', () {
    expect(trackingTokenFromUri(link), isNull);
    expect(isAckLink(link.replace(path: '/track/$token')), isFalse);
  });

  testWidgets(
    'opening and refreshing are anonymous reads, confirmation requires a tap',
    (tester) async {
      final requests = <http.Request>[];
      final api = RoadMateApi(
        MockClient((request) async {
          requests.add(request);
          return http.Response(
            jsonEncode({
              'ownerName': 'An',
              'alertType': 'crash',
              'lat': 10.7,
              'lng': 106.7,
              if (request.method == 'POST') 'ackedAt': '2026-01-01T10:00:00Z',
            }),
            200,
          );
        }),
      );
      await tester.pumpWidget(
        MaterialApp(
          home: AckPage(api: api, link: link),
        ),
      );
      await tester.pumpAndSettle();
      await tester.pump(const Duration(seconds: 16));
      await tester.pumpAndSettle();
      expect(requests.map((r) => r.method), ['GET', 'GET']);
      expect(find.text('Đang theo dõi'), findsNothing);
      expect(find.text('10.700000, 106.700000'), findsOneWidget);
      final confirm = find.text('Đã liên lạc được');
      await tester.ensureVisible(confirm);
      await tester.tap(confirm);
      await tester.pumpAndSettle();
      expect(find.text('Đã xác nhận liên lạc'), findsOneWidget);
      expect(requests.map((r) => r.method), ['GET', 'GET', 'POST']);
      for (final request in requests) {
        expect(request.url.path, '/api/v1/public/ack/$token');
        expect(request.headers.containsKey('Authorization'), isFalse);
        expect(request.headers.containsKey('X-Dev-Uid'), isFalse);
      }
      await tester.pumpWidget(const SizedBox());
    },
  );

  testWidgets('expired link offers no confirmation', (tester) async {
    final api = RoadMateApi(MockClient((_) async => http.Response('{}', 404)));
    await tester.pumpWidget(
      MaterialApp(
        home: AckPage(api: api, link: link),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.textContaining('hết hạn'), findsOneWidget);
    expect(find.text('Đã liên lạc được'), findsNothing);
  });
}
