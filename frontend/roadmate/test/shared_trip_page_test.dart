import 'dart:convert';

import 'package:flutter/foundation.dart' show kIsWeb;
import 'package:flutter/material.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:roadmate/main.dart';

class _TrackingClient extends http.BaseClient {
  int requestCount = 0;
  bool failRoute = false;

  @override
  Future<http.StreamedResponse> send(http.BaseRequest request) async {
    requestCount++;
    if (failRoute && request.url.path.endsWith('/route')) {
      return http.StreamedResponse(const Stream.empty(), 503, request: request);
    }
    final body = request.url.path.endsWith('/route')
        ? {'plannedPolyline': null, 'points': []}
        : {
            'ownerName': 'R. Rider',
            'title': 'Evening ride',
            'status': 'active',
            'destination': {'name': 'Home', 'lat': 10.2, 'lng': 106.2},
            'live': {
              'lat': 10.1,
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
