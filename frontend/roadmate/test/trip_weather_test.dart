import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:roadmate/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

class _WeatherBackend extends http.BaseClient {
  @override
  Future<http.StreamedResponse> send(http.BaseRequest request) async =>
      http.StreamedResponse(
        Stream.value(
          utf8.encode(
            jsonEncode({
              'tripId': 'trip-123',
              'failedCount': 0,
              'points': [
                {
                  'name': 'Đà Lạt',
                  'kind': 'origin',
                  'weather': {
                    'lat': 11.94,
                    'lng': 108.44,
                    'current': {
                      'temperatureC': 18,
                      'precipitationMm': 3.2,
                      'weatherCode': 61,
                      'description': 'Mưa rào',
                      'windKmh': 25,
                      'gustKmh': 52,
                    },
                    'hourly': [
                      {
                        'time': '2026-12-13T14:00:00Z',
                        'temperatureC': 17,
                        'precipitationMm': 4,
                        'description': 'Mưa rào',
                        'gustKmh': 55,
                      },
                    ],
                    'warnings': [
                      {
                        'code': 'HEAVY_RAIN',
                        'message': 'Mưa to có thể làm đường trơn.',
                      },
                      {
                        'code': 'STRONG_WIND',
                        'message': 'Gió mạnh ở điểm dừng này.',
                      },
                    ],
                  },
                },
                {
                  'name': 'Đồi Mộng Mơ',
                  'kind': 'waypoint',
                  'weather': {
                    'current': {
                      'temperatureC': 16,
                      'precipitationMm': 0,
                      'description': 'Trời quang',
                      'windKmh': 8,
                      'gustKmh': 12,
                    },
                    'hourly': <Object>[],
                    'warnings': <Object>[],
                  },
                },
              ],
            }),
          ),
        ),
        200,
        request: request,
      );
}

void main() {
  setUp(() => SharedPreferences.setMockInitialValues({}));

  testWidgets('shows weather and rain/wind warnings for stops', (tester) async {
    tester.view.physicalSize = const Size(1080, 2340);
    tester.view.devicePixelRatio = 3;
    addTearDown(tester.view.reset);

    await tester.pumpWidget(
      MaterialApp(
        theme: RoadMateTheme.light(),
        home: TripWeatherPage(
          api: RoadMateApi(_WeatherBackend(), baseUrl: 'http://x/api/v1'),
          tripId: 'trip-123',
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Thời tiết trên tuyến'), findsOneWidget);
    expect(find.text('Có cảnh báo thời tiết trên tuyến'), findsOneWidget);
    expect(find.text('Đà Lạt'), findsOneWidget);
    expect(find.text('Đồi Mộng Mơ'), findsOneWidget);
    expect(find.text('Mưa to có thể làm đường trơn.'), findsOneWidget);
    expect(find.text('Gió mạnh ở điểm dừng này.'), findsOneWidget);

    await expectLater(
      find.byType(TripWeatherPage),
      matchesGoldenFile('goldens/trip_weather.png'),
    );
  });
}
