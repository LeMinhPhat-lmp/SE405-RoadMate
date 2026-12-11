import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:roadmate/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

class _PathRecorder extends http.BaseClient {
  final paths = <String>[];

  @override
  Future<http.StreamedResponse> send(http.BaseRequest request) async {
    paths.add(request.url.path);
    final list =
        request.method == 'GET' &&
        (request.url.path.endsWith('/trips') ||
            request.url.path.endsWith('/emergency-contacts'));
    return http.StreamedResponse(
      Stream.value(utf8.encode(list ? '[]' : '{}')),
      200,
      request: request,
    );
  }
}

void main() {
  testWidgets('dev mode syncs the account before loading any screen', (
    tester,
  ) async {
    SharedPreferences.setMockInitialValues({});
    final client = _PathRecorder();
    await tester.pumpWidget(
      RoadMateApp(
        api: RoadMateApi(client, baseUrl: 'http://localhost:8080/api/v1'),
      ),
    );
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 100));

    expect(client.paths, isNotEmpty);
    expect(client.paths.first, '/api/v1/auth/sync');
    expect(client.paths.skip(1), isNotEmpty, reason: 'screens load after sync');
  });
}
