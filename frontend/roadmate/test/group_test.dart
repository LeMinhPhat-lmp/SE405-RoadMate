import 'dart:async';
import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:roadmate/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

final now = DateTime.utc(2026, 12, 13, 8, 0);

Map<String, dynamic> member(
  String id,
  String name, {
  String role = 'member',
  int? distance,
  Duration age = const Duration(seconds: 30),
  bool located = true,
  int? battery,
  DateTime? at,
}) => {
  'userId': id,
  'name': name,
  'role': role,
  'lat': located ? 10.9 : null,
  'lng': located ? 106.8 : null,
  'battery': battery,
  'locationUpdatedAt': located
      ? (at ?? now).subtract(age).toIso8601String()
      : null,
  'distanceToLeaderMeters': distance,
};

/// In-memory group backend recording every request.
class FakeGroupBackend extends http.BaseClient {
  FakeGroupBackend({this.leaderId = 'u-me'});
  final String leaderId;
  bool leaderIsMeOpen = false;
  Completer<void>? waitForRoute;
  final requests = <String>[];
  final bodies = <String, Object?>{};
  final messages = <Map<String, dynamic>>[];

  Map<String, dynamic> get group => {
    'id': 'g1',
    'name': 'Hội phượt SG – Đà Lạt',
    'code': 'RM7K2Q',
    'status': leaderIsMeOpen ? 'open' : 'riding',
    'leaderId': leaderId,
    'meeting': {'name': 'Cây xăng Thủ Đức', 'lat': 10.85, 'lng': 106.77},
    if (waitForRoute != null) ...{'destLat': 10.92, 'destLng': 106.91},
    'departAt': null,
    'maxMembers': 10,
    'members': [
      member(
        leaderId,
        leaderId == 'u-me' ? 'Minh Khang' : 'Hùng',
        role: 'leader',
        at: DateTime.now().toUtc(),
      ),
      if (leaderId != 'u-me')
        member('u-me', 'Minh Khang', distance: 900, at: DateTime.now().toUtc()),
      member(
        'u-dat',
        'Đạt',
        distance: 2400,
        battery: 21,
        at: DateTime.now().toUtc(),
      ),
    ],
  };

  @override
  Future<http.StreamedResponse> send(http.BaseRequest request) async {
    final path = request.url.path.replaceFirst('/api/v1', '');
    final key = '${request.method} $path';
    requests.add(key);
    final raw = request is http.Request ? request.body : '';
    bodies[key] = raw.isEmpty ? null : jsonDecode(raw);
    Object? body = <String, Object>{};
    var status = 200;
    if (key == 'GET /me') body = {'id': 'u-me', 'name': 'Minh Khang'};
    if (key == 'GET /groups') {
      body = [
        {
          'id': 'g1',
          'name': group['name'],
          'status': 'riding',
          'myRole': 'member',
          'memberCount': 3,
          if (messages.isNotEmpty) 'lastMessage': messages.last,
        },
      ];
    }
    if (key == 'GET /groups/g1' || key == 'POST /groups/join') body = group;
    if (key == 'POST /routes/directions') {
      await waitForRoute?.future;
      body = {'polyline': r'_p~iF~ps|U_ulLnnqC_mqNvxq`@'};
    }
    if (key == 'POST /groups') body = {...group, 'id': 'g1'};
    if (key == 'GET /groups/g1/messages/paged') {
      body = {'items': messages, 'hasMore': false};
    }
    if (key == 'GET /groups/g1/messages') body = messages;
    if (key == 'POST /groups/g1/messages') {
      final sent = Map<String, dynamic>.from(bodies[key]! as Map);
      final message = {
        'id': 'm${messages.length + 1}',
        'groupId': 'g1',
        'senderId': 'u-me',
        'senderName': 'Minh Khang',
        'type': sent['type'],
        'quickType': sent['quickType'],
        'text': sent['text'],
        'isDeleted': false,
        'createdAt': DateTime.now().toUtc().toIso8601String(),
      };
      messages.add(message);
      body = message;
      status = 201;
    }
    if (key == 'GET /trips' || key == 'GET /emergency-contacts') body = [];
    return http.StreamedResponse(
      Stream.value(utf8.encode(jsonEncode(body))),
      status,
      request: request,
    );
  }
}

RoadMateApi apiFor(FakeGroupBackend backend) =>
    RoadMateApi(backend, baseUrl: 'http://x/api/v1');

void main() {
  setUp(() => SharedPreferences.setMockInitialValues({}));

  group('GroupRules', () {
    test('a rider far from the leader with a fresh position is straggling', () {
      expect(
        GroupRules.isStraggler(member('a', 'A', distance: 2400), now),
        isTrue,
      );
    });

    test('distance warnings require an active ride and a fresh leader fix', () {
      final leader = member('l', 'L', role: 'leader');
      final rider = member('r', 'R', distance: 2400);
      expect(GroupRules.distantRiders([leader, rider], now, 'open'), isEmpty);
      expect(GroupRules.distantRiders([leader, rider], now, 'riding'), [rider]);
      leader['locationUpdatedAt'] = now
          .subtract(const Duration(minutes: 3))
          .toIso8601String();
      expect(GroupRules.distantRiders([leader, rider], now, 'riding'), isEmpty);
    });

    test('within 2 km is fine', () {
      expect(
        GroupRules.isStraggler(member('a', 'A', distance: 1900), now),
        isFalse,
      );
    });

    test('a stale position is not used (lost signal, not straggling)', () {
      final stale = member(
        'a',
        'A',
        distance: 5000,
        age: const Duration(minutes: 5),
      );
      expect(GroupRules.isFresh(stale, now), isFalse);
      expect(GroupRules.isStraggler(stale, now), isFalse);
    });

    test('the leader and riders without a position never straggle', () {
      expect(
        GroupRules.isStraggler(
          member('l', 'L', role: 'leader', distance: 9000),
          now,
        ),
        isFalse,
      );
      expect(
        GroupRules.isStraggler(member('a', 'A', located: false), now),
        isFalse,
      );
    });

    test('departure countdown and "ago" labels', () {
      expect(
        departCountdown(now.add(const Duration(minutes: 42, seconds: 18)), now),
        '00:42:18',
      );
      expect(
        departCountdown(now.subtract(const Duration(minutes: 1)), now),
        isNull,
      );
      expect(departCountdown(null, now), isNull);
      expect(
        formatAgo(now.subtract(const Duration(seconds: 20)), now),
        'vừa xong',
      );
      expect(
        formatAgo(now.subtract(const Duration(minutes: 6)), now),
        '6 phút trước',
      );
      expect(formatAgo(null, now), 'chưa có vị trí');
    });

    test('quick messages match the backend quickType values', () {
      expect(QuickMessage.all.map((m) => m.type), [
        'rest',
        'out_of_fuel',
        'need_help',
        'police',
      ]);
      expect(QuickMessage.of('out_of_fuel')!.label, 'Hết xăng');
      expect(QuickMessage.of('unknown'), isNull);
    });
  });

  group('group API', () {
    test('join, message and attach use the backend contract', () async {
      final backend = FakeGroupBackend();
      final api = apiFor(backend);
      await api.joinGroup('RM7K2Q');
      await api.sendGroupMessage(
        'g1',
        type: 'quick',
        clientId: 'c1',
        quickType: 'rest',
      );
      await api.attachTripToGroup('t1', 'g1');
      await api.getGroupMessages('g1', since: DateTime.utc(2026, 12, 13, 8));

      expect(backend.bodies['POST /groups/join'], {'code': 'RM7K2Q'});
      expect(
        (backend.bodies['POST /groups/g1/messages']! as Map)['quickType'],
        'rest',
      );
      expect(backend.bodies['PUT /trips/t1/group'], {'groupId': 'g1'});
      expect(backend.requests, contains('GET /groups/g1/messages'));
    });
  });

  group('screens', () {
    testWidgets('a late group route preserves the tile layer and manual pan', (
      tester,
    ) async {
      final backend = FakeGroupBackend()..waitForRoute = Completer<void>();
      await tester.pumpWidget(
        MaterialApp(
          home: GroupRoomPage(
            api: apiFor(backend),
            groupId: 'g1',
            myUserId: 'u-me',
          ),
        ),
      );
      await tester.pumpAndSettle();
      final map = find.byType(FlutterMap);
      final controller = tester.widget<FlutterMap>(map).mapController!;
      final tiles = tester.widget<TileLayer>(find.byType(TileLayer));
      final initial = controller.camera.center;
      await tester.drag(map, const Offset(60, 0));
      await tester.pumpAndSettle();
      final manual = controller.camera.center;
      expect(manual, isNot(initial));
      backend.waitForRoute!.complete();
      await tester.pumpAndSettle();
      expect(find.byType(PolylineLayer), findsOneWidget);
      expect(tester.widget<TileLayer>(find.byType(TileLayer)), same(tiles));
      expect(controller.camera.center, manual);
      await tester.pumpWidget(const SizedBox());
    });

    testWidgets('opening group chat marks the latest visible preview read', (
      tester,
    ) async {
      final backend = FakeGroupBackend();
      backend.messages.add({
        'id': 'm1',
        'groupId': 'g1',
        'senderId': 'u-dat',
        'senderName': 'Đạt',
        'createdAt': DateTime.now().toUtc().toIso8601String(),
        'type': 'text',
        'text': 'Hẹn ở cổng trường',
      });
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(body: GroupsPage(api: apiFor(backend))),
        ),
      );
      await tester.pumpAndSettle();
      expect(find.text('Đạt: Hẹn ở cổng trường'), findsOneWidget);
      expect(tester.widget<Badge>(find.byType(Badge)).isLabelVisible, isTrue);
      await tester.tap(find.byTooltip('Mở trò chuyện'));
      await tester.pumpAndSettle();
      expect(find.text('Hẹn ở cổng trường'), findsOneWidget);
      expect(find.text('Cây xăng Thủ Đức'), findsOneWidget);
      await tester.pageBack();
      await tester.pumpAndSettle();
      expect(tester.widget<Badge>(find.byType(Badge)).isLabelVisible, isFalse);
      await tester.pumpWidget(const SizedBox());
    });

    testWidgets('join a room by code opens the room', (tester) async {
      final backend = FakeGroupBackend(leaderId: 'u-hung');
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(body: GroupsPage(api: apiFor(backend))),
        ),
      );
      await tester.pumpAndSettle();
      expect(find.text('Hội phượt SG – Đà Lạt'), findsOneWidget);

      await tester.tap(find.text('Nhập mã'));
      await tester.pumpAndSettle();
      await tester.enterText(find.byType(TextField), 'rm7k2q');
      await tester.tap(find.text('Tham gia'));
      await tester.pump();
      await tester.pumpAndSettle();

      expect(backend.bodies['POST /groups/join'], {'code': 'RM7K2Q'});
      expect(find.byType(GroupRoomPage), findsOneWidget);
      // Leave the timers of the room page behind.
      await tester.pumpWidget(const SizedBox());
    });

    testWidgets('room warns about stragglers and lists members', (
      tester,
    ) async {
      final backend = FakeGroupBackend(leaderId: 'u-hung');
      await tester.pumpWidget(
        MaterialApp(
          home: GroupRoomPage(
            api: apiFor(backend),
            groupId: 'g1',
            myUserId: 'u-me',
          ),
        ),
      );
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 100));

      expect(find.text('Đạt cách trưởng đoàn hơn 2 km'), findsOneWidget);
      expect(find.text('Mã RM7K2Q'), findsOneWidget);
      await tester.scrollUntilVisible(
        find.textContaining('Minh Khang (bạn)'),
        200,
        scrollable: find.byType(Scrollable).last,
      );
      expect(find.textContaining('Hùng · trưởng đoàn'), findsOneWidget);
      // A member cannot see leader-only controls.
      expect(find.text('Cả đoàn xuất phát'), findsNothing);
      expect(find.byTooltip('Xoá khỏi nhóm'), findsNothing);
      await tester.pumpWidget(const SizedBox());
    });

    testWidgets('the leader gets start and remove controls', (tester) async {
      final backend = FakeGroupBackend()..leaderIsMeOpen = true;
      await tester.pumpWidget(
        MaterialApp(
          home: GroupRoomPage(
            api: apiFor(backend),
            groupId: 'g1',
            myUserId: 'u-me',
          ),
        ),
      );
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 100));
      await tester.scrollUntilVisible(
        find.text('Cả đoàn xuất phát'),
        200,
        scrollable: find.byType(Scrollable).last,
      );
      expect(find.text('Cả đoàn xuất phát'), findsOneWidget);
      await tester.scrollUntilVisible(
        find.byTooltip('Xoá khỏi nhóm'),
        200,
        scrollable: find.byType(Scrollable).last,
      );
      expect(find.byTooltip('Xoá khỏi nhóm'), findsOneWidget);
      await tester.pumpWidget(const SizedBox());
    });

    testWidgets('chat sends a quick message and shows it', (tester) async {
      final backend = FakeGroupBackend();
      await tester.pumpWidget(
        MaterialApp(
          home: GroupChatPage(
            api: apiFor(backend),
            group: backend.group,
            myUserId: 'u-me',
          ),
        ),
      );
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 100));
      expect(find.textContaining('Chưa có tin nhắn'), findsOneWidget);

      await tester.tap(find.text('⛽ Hết xăng'));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 100));

      expect(
        (backend.bodies['POST /groups/g1/messages']! as Map)['quickType'],
        'out_of_fuel',
      );
      expect(
        find.text('⛽ Hết xăng'),
        findsNWidgets(2),
        reason: 'chip + bubble',
      );
      await tester.pumpWidget(const SizedBox());
    });

    testWidgets(
      'long press replies by ID and lets the sender remove a message',
      (tester) async {
        final backend = FakeGroupBackend();
        backend.messages.add({
          'id': 'parent',
          'senderId': 'u-dat',
          'senderName': 'Đạt',
          'text': 'Nghỉ nhé',
          'type': 'text',
          'createdAt': '2026-12-01T10:00:00Z',
        });
        await tester.pumpWidget(
          MaterialApp(
            home: GroupChatPage(
              api: apiFor(backend),
              group: backend.group,
              myUserId: 'u-me',
            ),
          ),
        );
        await tester.pumpAndSettle();
        await tester.longPress(find.text('Nghỉ nhé'));
        await tester.pumpAndSettle();
        await tester.tap(find.text('Trả lời'));
        await tester.pumpAndSettle();
        await tester.enterText(find.byType(TextField), 'Được');
        await tester.tap(find.byTooltip('Gửi'));
        await tester.pumpAndSettle();
        expect(
          (backend.bodies['POST /groups/g1/messages']
              as Map)['replyToMessageId'],
          'parent',
        );
        await tester.longPress(find.text('Được'));
        await tester.pumpAndSettle();
        await tester.tap(find.text('Xoá tin nhắn'));
        await tester.pumpAndSettle();
        await tester.tap(find.text('Xoá'));
        await tester.pumpAndSettle();
        expect(backend.requests, contains('DELETE /groups/g1/messages/m2'));
        expect(find.text('Tin nhắn đã bị xoá'), findsOneWidget);
        await tester.pumpWidget(const SizedBox());
      },
    );

    testWidgets('sending cannot skip a peer message between polls', (
      tester,
    ) async {
      final backend = FakeGroupBackend();
      await tester.pumpWidget(
        MaterialApp(
          home: GroupChatPage(
            api: apiFor(backend),
            group: backend.group,
            myUserId: 'u-me',
          ),
        ),
      );
      await tester.pump();
      backend.messages.add({
        'id': 'peer',
        'text': 'Đi chậm',
        'senderName': 'An',
        'senderId': 'u-a',
        'type': 'text',
        'createdAt': DateTime.now()
            .toUtc()
            .subtract(const Duration(seconds: 1))
            .toIso8601String(),
      });
      await tester.enterText(find.byType(TextField), 'Đồng ý');
      await tester.tap(find.byTooltip('Gửi'));
      await tester.pump();
      await tester.pump(const Duration(seconds: 5));
      await tester.pump(const Duration(milliseconds: 500));
      expect(find.text('Đi chậm'), findsOneWidget);
      expect(find.text('Đồng ý'), findsOneWidget);
      expect(
        backend.requests.where((r) => r.endsWith('/messages/paged')).length,
        2,
      );
      await tester.pumpWidget(const SizedBox());
    });

    testWidgets('all group screens fit a narrow phone without overflow', (
      tester,
    ) async {
      tester.view.physicalSize = const Size(1080, 2340);
      tester.view.devicePixelRatio = 3; // 360 x 780, like a Pixel 5
      addTearDown(tester.view.reset);
      final backend = FakeGroupBackend(leaderId: 'u-hung');
      for (final page in <Widget>[
        Scaffold(body: GroupsPage(api: apiFor(backend))),
        GroupRoomPage(api: apiFor(backend), groupId: 'g1', myUserId: 'u-me'),
        GroupChatPage(
          api: apiFor(backend),
          group: backend.group,
          myUserId: 'u-me',
        ),
      ]) {
        await tester.pumpWidget(
          MaterialApp(theme: RoadMateTheme.dark(), home: page),
        );
        await tester.pump();
        await tester.pump(const Duration(milliseconds: 100));
        // Any RenderFlex overflow fails the test.
      }
      await tester.pumpWidget(const SizedBox());
    });
  });
}
