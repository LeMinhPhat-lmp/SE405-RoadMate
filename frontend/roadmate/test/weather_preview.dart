import 'dart:convert';

import 'package:flutter/material.dart';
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
                    'current': {
                      'temperatureC': 18,
                      'precipitationMm': 3.2,
                      'description': 'Mưa rào',
                      'windKmh': 25,
                      'gustKmh': 52,
                    },
                    'hourly': [
                      {
                        'time': '2026-12-13T14:00:00Z',
                        'temperatureC': 17,
                        'precipitationMm': 4,
                      },
                      {
                        'time': '2026-12-13T15:00:00Z',
                        'temperatureC': 17,
                        'precipitationMm': 3,
                      },
                      {
                        'time': '2026-12-13T16:00:00Z',
                        'temperatureC': 18,
                        'precipitationMm': 1,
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
                {
                  'name': 'Hồ Xuân Hương',
                  'kind': 'destination',
                  'weather': {
                    'current': {
                      'temperatureC': 19,
                      'precipitationMm': 0.2,
                      'description': 'Nhiều mây',
                      'windKmh': 12,
                      'gustKmh': 20,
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

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  SharedPreferences.setMockInitialValues({});
  runApp(
    MaterialApp(
      theme: RoadMateTheme.light(),
      home: TripWeatherPage(
        api: RoadMateApi(_WeatherBackend(), baseUrl: 'http://x/api/v1'),
        tripId: 'trip-123',
      ),
    ),
  );
}
