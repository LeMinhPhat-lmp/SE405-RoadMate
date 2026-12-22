import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:roadmate/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

http.Response response(Object data, [int status = 200]) =>
    http.Response.bytes(utf8.encode(jsonEncode(data)), status);

void main() {
  setUp(() => SharedPreferences.setMockInitialValues({}));

  test(
    'sync repairs the email fallback only and never sends an email as fallback',
    () async {
      final writes = <Map>[];
      var current = 'TEST@example.com';
      final api = RoadMateApi(
        MockClient((r) async {
          final data = jsonDecode(r.body) as Map;
          writes.add(data);
          if (r.method == 'PUT') current = data['name'];
          return response({'email': 'test@example.com', 'name': current});
        }),
      );
      await api.syncUser(' Phát ', repairEmailName: true);
      expect(current, 'Phát');
      expect(writes.length, 2);
      await api.syncUser('Other', repairEmailName: true);
      expect(current, 'Phát');
      await api.syncUser(null, repairEmailName: true);
      expect(writes.length, 4);
      expect(writes.last['name'], isNull);
      expect(
        profileName({'name': 'a@b.vn', 'email': 'a@b.vn'}),
        isNot('a@b.vn'),
      );
    },
  );

  testWidgets(
    'aligned profile values and account-specific local phone with no write to API',
    (tester) async {
      tester.view.devicePixelRatio = 1;
      tester.view.physicalSize = const Size(320, 820);
      addTearDown(tester.view.reset);
      var id = 'a';
      final methods = <String>[];
      final api = RoadMateApi(
        MockClient((r) async {
          methods.add(r.method);
          return response(
            r.url.path.endsWith('/me')
                ? {
                    'name': 'Minh Phát',
                    'email': 'me@example.com',
                    'id': id,
                    'vehicleType': 'Xe máy · Exciter 155',
                    'plateNumber': '59-X1 123.45',
                    'bloodType': 'O+',
                  }
                : [],
          );
        }),
      );
      Future<void> show() async {
        await tester.pumpWidget(
          MaterialApp(
            home: Scaffold(
              body: ProfilePage(api: api, key: ValueKey(id)),
            ),
          ),
        );
        await tester.pumpAndSettle();
      }

      await show();
      for (final width in [320.0, 390.0]) {
        tester.view.physicalSize = Size(width, 820);
        await tester.pumpAndSettle();
        final levels = [
          for (final label in ['Nhóm máu', 'Biển số', 'Xe'])
            tester.getTopLeft(find.text(label)).dy,
        ];
        expect(levels.toSet(), hasLength(1));
      }
      await tester.tap(find.text('Thông tin cá nhân'));
      await tester.pumpAndSettle();
      final phone = find.byType(TextField).last;
      await tester.enterText(phone, '123');
      await tester.tap(find.text('Lưu thông tin'));
      await tester.pumpAndSettle();
      expect(find.textContaining('hợp lệ'), findsOneWidget);
      await tester.enterText(phone, '0901 234 567');
      await tester.tap(find.text('Lưu thông tin'));
      await tester.pumpAndSettle();
      expect(find.textContaining('0901234567'), findsOneWidget);
      id = 'b';
      await show();
      expect(find.textContaining('0901234567'), findsNothing);
      id = 'a';
      await show();
      await tester.tap(find.byTooltip('Sửa hồ sơ'));
      await tester.pumpAndSettle();
      await tester.enterText(phone, '');
      await tester.tap(find.text('Lưu thông tin'));
      await tester.pumpAndSettle();
      expect(find.textContaining('0901234567'), findsNothing);
      expect(methods.toSet(), {'GET'});
    },
  );

  test('public tracking host changes only when explicitly configured', () {
    const url = 'https://roadmate.app/track/0123456789abcdef0123456789abcdef';
    expect(
      extractTrackingToken('$trackingSharePrefix $url'),
      url.split('/').last,
    );
    expect(trackingShareUrl(url, viewer: ''), url);
    expect(
      trackingShareUrl(url, viewer: 'https://viewer.example/'),
      url.replaceFirst('roadmate.app', 'viewer.example'),
    );
    expect(
      () => trackingShareUrl(url, viewer: 'http://viewer.example'),
      throwsFormatException,
    );
  });
}
