import 'dart:async';
import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_markdown_plus/flutter_markdown_plus.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:roadmate/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

http.Response _json(Object value) =>
    http.Response.bytes(utf8.encode(jsonEncode(value)), 200);

Map<String, Object?> _session(String id, {String? tripId}) => {
  'id': id,
  'title': 'Hành trình $id',
  'tripId': tripId,
  'lastMessageAt': '2026-12-20T07:00:00Z',
};

http.Response _reply(http.Request request) {
  final body = jsonDecode(request.body);
  return _json({
    'session': _session(body['sessionId'] ?? 's1', tripId: body['tripId']),
    'userMessage': {'role': 'user', 'content': body['content']},
    'assistantMessage': {
      'role': 'assistant',
      'content': '**Gợi ý**\n\n- Áo mưa\n- Găng tay\n\n![Bản đồ](https://example.org/map.jpg)',
    },
  });
}

Future<void> _tap(WidgetTester tester, Finder finder) async {
  await tester.tap(finder);
  await tester.pumpAndSettle();
}

void main() {
  setUp(() => SharedPreferences.setMockInitialValues({'devUid': 'rider'}));

  for (final (code, detail, expected) in [
    ('LLM_PROVIDER_ERROR', 'Gemini trả về HTTP 404.', '404'),
    ('LLM_BAD_REQUEST', 'internal detail', '400'),
    ('LLM_MODEL_UNAVAILABLE', 'internal detail', 'Mô hình AI không khả dụng'),
    ('LLM_EMPTY_RESPONSE', 'internal detail', 'không trả về nội dung'),
  ]) {
    testWidgets('distinguishes $code from other HTTP 502 responses', (
      tester,
    ) async {
      tester.view.physicalSize = const Size(320, 568);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.reset);
      final api = RoadMateApi(
        MockClient(
          (_) async => http.Response.bytes(
            utf8.encode(
              jsonEncode({
                'code': code,
                'detail': detail,
                'traceId': '27673259444ab1218303db8c3ade3e2f',
              }),
            ),
            502,
          ),
        ),
      );
      await tester.pumpWidget(MaterialApp(home: AssistantPage(api: api)));
      await tester.enterText(find.byType(TextField), 'Xin chào');
      await tester.pump();
      await _tap(tester, find.byTooltip('Gửi'));
      final error = tester.widget<SelectableText>(find.byType(SelectableText));
      expect(error.data, contains(expected));
      expect(error.data, contains('27673259444ab1218303db8c3ade3e2f'));
      expect(error.data, isNot(contains('internal detail')));
      expect(find.text('Xin chào'), findsOneWidget);
    });
  }

  testWidgets('500 shows a trace ID without exposing internal error details', (
    tester,
  ) async {
    final api = RoadMateApi(
      MockClient(
        (_) async => http.Response(
          jsonEncode({'traceId': 'ab1234', 'detail': 'internal exception'}),
          500,
        ),
      ),
    );
    await tester.pumpWidget(MaterialApp(home: AssistantPage(api: api)));
    await tester.enterText(find.byType(TextField), 'Xin chào');
    await tester.pump();
    await _tap(tester, find.byTooltip('Gửi'));
    final error = tester.widget<SelectableText>(find.byType(SelectableText));
    expect(error.data, contains('ab1234'));
    expect(error.data, isNot(contains('internal exception')));
    expect(find.text('Xin chào'), findsOneWidget);
  });

  testWidgets(
    'Home opens general chat, renders Markdown and reuses the session',
    (tester) async {
      tester.view.physicalSize = const Size(360, 740);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.reset);
      final requests = <http.Request>[];
      final api = RoadMateApi(
        MockClient((request) async {
          if (request.url.path.endsWith('/trips')) return _json([]);
          if (request.url.path.endsWith('/me')) return _json({'name': 'Phát'});
          requests.add(request);
          return _reply(request);
        }),
      );
      final runtime = TripRuntime(api);
      addTearDown(runtime.dispose);
      await tester.pumpWidget(
        MaterialApp(
          theme: RoadMateTheme.light(),
          home: Scaffold(
            body: HomePage(api: api, runtime: runtime, onTripCreated: (_) {}),
          ),
        ),
      );
      await tester.pumpAndSettle();
      await _tap(tester, find.text('RoadMate AI'));
      expect(requests, isEmpty);
      const question = 'Đi phượt hai ngày cần mang gì?';
      await _tap(tester, find.text(question));
      expect(requests.single.method, 'POST');
      expect(requests.single.url.path, '/api/v1/chatbot/ask');
      expect(requests.single.headers['X-Dev-Uid'], 'rider');
      expect(jsonDecode(requests.single.body), {'content': question});
      expect(find.byType(MarkdownBody), findsOneWidget);
      expect(find.text('Gợi ý', findRichText: true), findsOneWidget);
      expect(find.text('Bản đồ'), findsOneWidget);
      expect(find.byType(Image), findsNothing);
      await tester.enterText(find.byType(TextField), '  Còn gì nữa? ');
      await tester.pump();
      await _tap(tester, find.byTooltip('Gửi'));
      expect(jsonDecode(requests.last.body), {
        'content': 'Còn gì nữa?',
        'sessionId': 's1',
      });
      await _tap(tester, find.byTooltip('Cuộc trò chuyện mới'));
      expect(find.byType(MarkdownBody), findsNothing);
      expect(requests, hasLength(2));
    },
  );

  testWidgets(
    'trip chat locks pending sends and retries a failed question once',
    (tester) async {
      final requests = <http.Request>[];
      final first = Completer<http.Response>();
      final api = RoadMateApi(
        MockClient((request) async {
          requests.add(request);
          return requests.length == 1 ? first.future : _reply(request);
        }),
      );
      await tester.pumpWidget(
        MaterialApp(
          theme: RoadMateTheme.dark(),
          home: AssistantPage(api: api, tripId: 't1', tripTitle: 'Đà Lạt'),
        ),
      );
      expect(find.text('Đà Lạt'), findsOneWidget);
      const prompt = 'Tóm tắt lộ trình của tôi';
      await tester.tap(find.text(prompt));
      await tester.pump();
      expect(find.text('RoadMate AI đang trả lời…'), findsOneWidget);
      expect(tester.widget<TextField>(find.byType(TextField)).enabled, isFalse);
      expect(jsonDecode(requests.single.body), {
        'content': prompt,
        'tripId': 't1',
      });
      await tester.pump(const Duration(seconds: 15));
      expect(find.text('RoadMate AI đang trả lời…'), findsOneWidget);
      first.complete(http.Response('', 429));
      await tester.pumpAndSettle();
      expect(
        tester.widget<TextField>(find.byType(TextField)).controller!.text,
        prompt,
      );
      await _tap(tester, find.text('Thử lại'));
      expect(requests, hasLength(2));
      expect(requests.last.body, requests.first.body);
      expect(find.text(prompt), findsOneWidget);
      expect(find.text('Thử lại'), findsNothing);
      await tester.enterText(find.byType(TextField), 'Tiếp tục');
      await tester.pump();
      await _tap(tester, find.byTooltip('Gửi'));
      expect(jsonDecode(requests.last.body), {
        'content': 'Tiếp tục',
        'sessionId': 's1',
      });
    },
  );

  testWidgets(
    'pages history, resumes a general chat during a ride and confirms deletion',
    (tester) async {
      final requests = <http.Request>[];
      final api = RoadMateApi(
        MockClient((request) async {
          requests.add(request);
          final cursor = request.url.queryParameters['cursor'];
          if (request.method == 'DELETE') return http.Response('', 204);
          if (request.method == 'POST') return _reply(request);
          if (request.url.path.endsWith('/sessions')) {
            return _json(
              cursor == null
                  ? {
                      'items': [_session('s1', tripId: 't1')],
                      'nextCursor': 'a+b=',
                    }
                  : {
                      'items': [_session('s2')],
                    },
            );
          }
          return _json(
            cursor == null
                ? {
                    'items': [
                      {'role': 'user', 'content': 'Câu hỏi trước'},
                    ],
                    'nextCursor': 'next',
                  }
                : {
                    'items': [
                      {'role': 'assistant', 'content': 'Trả lời trước'},
                    ],
                  },
          );
        }),
      );
      await tester.pumpWidget(
        MaterialApp(
          home: AssistantPage(api: api, tripId: 't1', tripTitle: 'Đà Lạt'),
        ),
      );
      await tester.enterText(find.byType(TextField), 'Bản nháp');
      await _tap(tester, find.byTooltip('Lịch sử trò chuyện'));
      await _tap(tester, find.text('Xem thêm'));
      expect(requests.last.url.queryParameters['cursor'], 'a+b=');
      await _tap(tester, find.text('Hành trình s2'));
      expect(requests.last.url.path, '/api/v1/chatbot/sessions/s2/messages');
      expect(requests.last.url.queryParameters['cursor'], 'next');
      expect(find.text('Đà Lạt'), findsNothing);
      expect(
        tester.getTopLeft(find.text('Câu hỏi trước')).dy,
        lessThan(tester.getTopLeft(find.byType(MarkdownBody)).dy),
      );
      await tester.enterText(find.byType(TextField), 'Hỏi tiếp');
      await tester.pump();
      await _tap(tester, find.byTooltip('Gửi'));
      expect(jsonDecode(requests.last.body), {
        'content': 'Hỏi tiếp',
        'sessionId': 's2',
      });
      await _tap(tester, find.byTooltip('Lịch sử trò chuyện'));
      await _tap(tester, find.text('Xem thêm'));
      final delete = find.byTooltip('Xóa cuộc trò chuyện').last;
      await _tap(tester, delete);
      await _tap(tester, find.text('Hủy'));
      expect(requests.where((request) => request.method == 'DELETE'), isEmpty);
      await _tap(tester, delete);
      await _tap(tester, find.text('Xóa'));
      expect(requests.last.method, 'DELETE');
      expect(requests.last.url.path, '/api/v1/chatbot/sessions/s2');
      await _tap(tester, find.byType(CloseButton));
      expect(find.text('Đà Lạt'), findsOneWidget);
      expect(find.text('Bản nháp'), findsOneWidget);
      expect(find.byType(MarkdownBody), findsNothing);
    },
  );

  testWidgets('failed history pages can be retried before continuing a chat', (
    tester,
  ) async {
    var sessions = 0;
    var messages = 0;
    final api = RoadMateApi(
      MockClient((request) async {
        if (request.url.path.endsWith('/sessions')) {
          if (++sessions == 1) return http.Response('', 503);
          return _json({
            'items': [_session('s1')],
          });
        }
        if (++messages == 1) return http.Response('', 503);
        return _json({
          'items': [
            {'role': 'user', 'content': 'Đã khôi phục'},
          ],
        });
      }),
    );
    await tester.pumpWidget(MaterialApp(home: AssistantPage(api: api)));
    await _tap(tester, find.byTooltip('Lịch sử trò chuyện'));
    await _tap(tester, find.text('Thử lại'));
    await _tap(tester, find.text('Hành trình s1'));
    expect(find.byType(TextField), findsNothing);
    await _tap(tester, find.text('Không tải được tin nhắn. Thử lại'));
    expect(find.text('Đã khôi phục'), findsOneWidget);
    expect(find.byType(TextField), findsOneWidget);
  });

  testWidgets('empty and oversized drafts stay local on a narrow phone', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(320, 568);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    var requests = 0;
    final api = RoadMateApi(
      MockClient((request) async {
        requests++;
        return _reply(request);
      }),
    );
    await tester.pumpWidget(
      MaterialApp(
        theme: RoadMateTheme.dark(),
        home: AssistantPage(
          api: api,
          tripId: 't1',
          tripTitle: 'Đà Lạt → Thành phố Hồ Chí Minh',
        ),
      ),
    );
    await tester.enterText(find.byType(TextField), '   ');
    await tester.pump();
    await _tap(tester, find.byTooltip('Gửi'));
    await tester.enterText(find.byType(TextField), '🚲' * 2001);
    await tester.pump();
    expect(find.text('4002/4000'), findsOneWidget);
    expect(find.byTooltip('Gửi'), findsNothing);
    expect(requests, 0);
  });
}
