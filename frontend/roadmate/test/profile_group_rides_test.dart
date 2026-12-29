import 'dart:async';
import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:latlong2/latlong.dart';
import 'package:roadmate/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

http.Response response(Object data, [int status = 200]) =>
    http.Response.bytes(utf8.encode(jsonEncode(data)), status);

class _Riding extends TripRuntime {
  _Riding(super.api);
  @override
  bool get isTracking => activeTripId != null;

  @override
  Future<void> startTracking(
    String tripId, {
    Map<String, dynamic>? tripData,
  }) async {
    activeTripId = tripId;
    trip = tripData;
  }

  @override
  LatLng get latestPoint => const LatLng(10, 106);
}

const start = {'name': 'UIT', 'lat': 10.87, 'lng': 106.8};
const end = {'name': 'Bãi Sau', 'lat': 10.34, 'lng': 107.08};
const stop = {'name': 'Trạm dừng', 'lat': 10.61, 'lng': 106.94};
final group = <String, dynamic>{
  'id': 'g',
  'name': 'Đi biển',
  'status': 'riding',
  'leaderId': 'leader',
  'meeting': start,
  'destName': end['name'],
  'destLat': end['lat'],
  'destLng': end['lng'],
  'members': [],
  'description': groupItinerary([stop]),
};

void main() {
  setUp(() => SharedPreferences.setMockInitialValues({}));

  testWidgets('mounted preview fits a short screen and never sends SOS', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(680, 360);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    final api = RoadMateApi(
      MockClient((_) async => throw StateError('no network')),
    );
    final ride = _Riding(api)
      ..activeTripId = 'trip'
      ..voiceEnabled = false;
    final key = GlobalKey<NavigatorState>();
    await tester.pumpWidget(
      MaterialApp(navigatorKey: key, home: const SizedBox()),
    );
    ride.simulateCrash();
    final event = ride.incident.event!;
    expect(event.risk, CrashRisk.emergency);
    unawaited(key.currentState!.push(CrashAlertPage.route(ride, event)));
    await tester.pumpAndSettle();
    expect(find.textContaining('Mô phỏng'), findsOneWidget);
    final close = find.text('Kết thúc thử');
    await tester.ensureVisible(close);
    await tester.pumpAndSettle();
    await tester.tap(close);
    await tester.pump(const Duration(milliseconds: 300));
    await tester.pumpAndSettle();
    expect(ride.incident.active, isFalse);
    expect(ride.alerts.active, isFalse);
    expect(find.byType(CrashAlertPage), findsNothing);
    await tester.pumpWidget(const SizedBox());
    ride.dispose();
    api.dispose();
  });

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
    'private profile values and account-specific local phone with no write to API',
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
        expect(find.text('59-X1 123.45'), findsNothing);
        expect(find.text('O+'), findsNothing);
        expect(find.text('Xe máy · Exciter 155'), findsOneWidget);
        expect(find.text('Thông tin y tế & xe'), findsOneWidget);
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

  test('settings preserve visibility and directions include ordered private group stops', () async {
    final api = RoadMateApi(
      MockClient((r) async {
        final body = jsonDecode(r.body) as Map;
        if (r.method == 'PATCH') {
          expect(r.url.path, endsWith('/groups/g/settings'));
          expect(body['destLat'], end['lat']);
          expect(body['originLng'], start['lng']);
          expect(body.containsKey('visibility'), isFalse);
          return response({...group, ...body});
        }
        expect(r.url.path, endsWith('/routes/directions'));
        expect(body['waypoints'], [
          {'lat': stop['lat'], 'lng': stop['lng']},
        ]);
        return response({'distanceKm': 100.0, 'etaMinutes': 150});
      }),
    );
    final room = await api.setGroupRoute(
      'g',
      end,
      origin: start,
      description: groupItinerary([stop]),
    );
    final draft = await GroupRoutePlan.fromGroup(room)!.calculate(api);
    expect(draft.waypoints.single['name'], stop['name']);
    expect(draft.route['etaMinutes'], 150);
    expect(
      GroupRoutePlan.fromGroup({...group, 'description': 'hello'})!.stops,
      isEmpty,
    );
    expect(GroupRoutePlan.fromGroup({...group, 'destLat': null}), isNull);
  });

  testWidgets(
    'leader previews route and retries PATCH without creating a second group',
    (tester) async {
      SharedPreferences.setMockInitialValues({
        'recent_places': [jsonEncode(start), jsonEncode(end), jsonEncode(stop)],
      });
      tester.view.physicalSize = const Size(360, 740);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.reset);
      var creates = 0;
      var updates = 0;
      final api = RoadMateApi(
        MockClient((r) async {
          final path = r.url.path;
          if (path.endsWith('/groups')) {
            if (r.method == 'GET') return response([]);
            creates++;
            return response(group);
          }
          if (path.endsWith('/settings')) {
            updates++;
            final body = jsonDecode(r.body) as Map;
            expect(body['destName'], end['name']);
            expect(body['description'], contains('Trạm dừng'));
            return updates == 1 ? response({}, 503) : response(group);
          }
          if (path.endsWith('/groups/g')) return response(group);
          if (path.endsWith('/directions')) {
            return response({'distanceKm': 100.0, 'etaMinutes': 150});
          }
          return response({'id': 'leader'});
        }),
      );
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(body: GroupsPage(api: api)),
        ),
      );
      await tester.pumpAndSettle();
      Future<void> tap(String label) async {
        final target = find.text(label).last;
        await tester.ensureVisible(target);
        await tester.pumpAndSettle();
        await tester.tap(target);
        await tester.pumpAndSettle();
      }

      await tap('Tạo nhóm');
      await tester.enterText(find.byType(TextField).last, 'Đi biển');
      await tap('Điểm tập trung');
      await tap('UIT');
      await tap('Điểm đến');
      await tap('Bãi Sau');
      await tap('Thêm điểm dừng');
      await tap('Trạm dừng');
      expect(find.byType(RoadMap), findsOneWidget);
      await tap('Tạo phòng');
      await tap('Thử lưu lại lộ trình');
      expect(creates, 1);
      expect(updates, 2);
      expect(find.byType(GroupRoomPage), findsOneWidget);
      await tester.pumpWidget(const SizedBox());
    },
  );

  testWidgets(
    'group route opens the safety step with both sharing controls off',
    (tester) async {
      final api = RoadMateApi(
        MockClient((r) async {
          if (r.url.path.endsWith('/groups/g')) return response(group);
          if (r.url.path.endsWith('/emergency-contacts')) return response([]);
          if (r.url.path.endsWith('/directions')) {
            return response({'distanceKm': 100.0, 'etaMinutes': 150});
          }
          return response({'id': 'me'});
        }),
      );
      final runtime = TripRuntime(api);
      await tester.pumpWidget(
        MaterialApp(
          home: GroupRoomPage(
            api: api,
            runtime: runtime,
            groupId: 'g',
            myUserId: 'me',
          ),
        ),
      );
      await tester.pumpAndSettle();
      final join = find.text('Bắt đầu chuyến đi cùng đoàn');
      await tester.scrollUntilVisible(
        join,
        100,
        scrollable: find.byType(Scrollable).last,
      );
      await tester.tap(join);
      await tester.pumpAndSettle();
      final safety = tester.widget<TripSafetyPage>(find.byType(TripSafetyPage));
      expect(safety.draft.destination['name'], 'Bãi Sau');
      expect(safety.groupId, 'g');
      expect(safety.draft.waypoints.single['name'], 'Trạm dừng');
      expect(
        tester
            .widgetList<SwitchListTile>(find.byType(SwitchListTile))
            .map((s) => s.value),
        [false, false],
      );
      await tester.pumpWidget(const SizedBox());
      runtime.dispose();
    },
  );

  for (final consent in [true, false]) {
    testWidgets('personal trip with group sharing set to $consent', (
      tester,
    ) async {
      const channel =
          'dev.flutter.pigeon.wakelock_plus_platform_interface.WakelockPlusApi.toggle';
      tester.binding.defaultBinaryMessenger.setMockMessageHandler(
        channel,
        (_) async => const StandardMessageCodec().encodeMessage([null]),
      );
      addTearDown(
        () => tester.binding.defaultBinaryMessenger.setMockMessageHandler(
          channel,
          null,
        ),
      );
      final writes = <String>[];
      final api = RoadMateApi(
        MockClient((r) async {
          final path = r.url.path.split('/api/v1').last;
          if (r.method == 'GET') {
            if (path == '/groups/g') return response(group);
            if (path == '/emergency-contacts') {
              return response([
                {'id': 'c', 'name': 'Contact', 'priority': 1},
              ]);
            }
            return response({'id': 'me'});
          }
          final body = jsonDecode(r.body) as Map;
          if (path == '/routes/directions') {
            return response({'distanceKm': 100.0, 'etaMinutes': 150});
          }
          writes.add('${r.method} $path');
          if (path == '/trips') {
            expect(body['liveShare'], false);
            expect(body['destination']['name'], end['name']);
            expect(body['waypoints'].single['name'], stop['name']);
            return response({'id': 'trip'});
          }
          if (path == '/trips/trip/start') {
            return response({
              'trip': {'id': 'trip', 'origin': start, 'destination': end},
            });
          }
          expect(body, {'groupId': 'g'});
          return response({});
        }),
      );
      final runtime = _Riding(api);
      final draft = await GroupRoutePlan.fromGroup(group)!.calculate(api);
      await tester.pumpWidget(
        MaterialApp(
          home: TripSafetyPage(
            api: api,
            runtime: runtime,
            draft: draft,
            groupId: 'g',
            groupName: 'Đi biển',
          ),
        ),
      );
      await tester.pumpAndSettle();
      if (consent) {
        await tester.tap(find.text('Chia sẻ vị trí với Đi biển'));
        await tester.pumpAndSettle();
      }
      await tester.tap(find.text('Bắt đầu ngay'));
      await tester.pumpAndSettle();
      expect(find.text('Gắn trên giá đỡ xe máy'), findsOneWidget);
      expect(writes, isEmpty);
      await tester.tap(find.text('Quay lại'));
      await tester.pumpAndSettle();
      expect(writes, isEmpty);
      await tester.tap(find.text('Bắt đầu ngay'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Đã gắn chắc chắn'));
      await tester.pump();
      await tester.pump(const Duration(seconds: 1));
      expect(writes, [
        'POST /trips',
        'POST /trips/trip/start',
        if (consent) 'PUT /trips/trip/group',
      ]);
      expect(runtime.tripGroupId, consent ? 'g' : null);
      expect(find.byType(NavigationPage), findsOneWidget);
      await tester.pumpWidget(const SizedBox());
      runtime.dispose();
    });
  }

  testWidgets('closing a room detaches the active trip on the server', (
    tester,
  ) async {
    var detached = false;
    final api = RoadMateApi(
      MockClient((r) async {
        detached =
            r.method == 'PUT' &&
            r.url.path.endsWith('/trips/t/group') &&
            jsonDecode(r.body)['groupId'] == null;
        return response({});
      }),
    );
    final runtime = TripRuntime(api)
      ..activeTripId = 't'
      ..trip = {'groupId': 'g'};
    runtime.receiveGroup({'groupId': 'g', 'status': 'closed'});
    await tester.pump();
    expect(detached, isTrue);
    expect(runtime.tripGroupId, isNull);
    runtime.dispose();
  });

  testWidgets('a slow group read cannot restore a revoked or detached group', (
    tester,
  ) async {
    final pending = Completer<http.Response>();
    final api = RoadMateApi(MockClient((r) => pending.future));
    final runtime = TripRuntime(api)..trip = {'groupId': 'g'};
    final read = runtime.refreshRideGroup();
    runtime.setTripGroup(null);
    pending.complete(response(group));
    await read;
    expect(runtime.groupSnapshot, isNull);
    runtime.setTripGroup('g');
    runtime.receiveGroup({'groupId': 'g', 'status': 'closed'});
    expect(runtime.tripGroupId, isNull);
    runtime.dispose();
    final revoked = TripRuntime(
      RoadMateApi(MockClient((r) async => response({}, 403))),
    )..trip = {'groupId': 'g'};
    await revoked.refreshRideGroup();
    expect(revoked.tripGroupId, isNull);
    revoked.dispose();
  });

  testWidgets(
    'heartbeat positions on navigation exclude self, expire and detach',
    (tester) async {
      const channel =
          'dev.flutter.pigeon.wakelock_plus_platform_interface.WakelockPlusApi.toggle';
      tester.binding.defaultBinaryMessenger.setMockMessageHandler(
        channel,
        (_) async => const StandardMessageCodec().encodeMessage([null]),
      );
      addTearDown(
        () => tester.binding.defaultBinaryMessenger.setMockMessageHandler(
          channel,
          null,
        ),
      );
      final now = DateTime.now().toUtc();
      final snapshot = {
        'groupId': 'g',
        'status': 'riding',
        'members': [
          for (final name in ['me', 'An', 'Bình', 'Huy'])
            {
              'userId': name,
              'name': name,
              'role': name == 'An' ? 'leader' : 'member',
              'lat': 10.0001,
              'lng': 106,
              'locationUpdatedAt': now
                  .subtract(
                    Duration(
                      minutes: name == 'Huy'
                          ? 6
                          : name == 'Bình'
                          ? 3
                          : 0,
                    ),
                  )
                  .toIso8601String(),
            },
        ],
      };
      final api = RoadMateApi(
        MockClient((r) async => response({'group': snapshot})),
      );
      final runtime = _Riding(api)
        ..activeTripId = 't'
        ..trip = {
          'groupId': 'g',
          'origin': {'lat': 10, 'lng': 106},
          'destination': end,
        }
        ..profile = const SafetyProfile(me: {'id': 'me'});
      final heartbeat = await api.heartbeat(
        't',
        lat: 10,
        lng: 106,
        networkOk: true,
      );
      runtime.receiveGroup(heartbeat!);
      await tester.pumpWidget(
        MaterialApp(
          home: NavigationPage(api: api, runtime: runtime),
        ),
      );
      await tester.pump();
      await tester.pump(const Duration(seconds: 1));
      expect(find.text('An'), findsOneWidget);
      expect(find.text('Bình · cũ'), findsOneWidget);
      expect(find.text('me'), findsNothing);
      expect(find.textContaining('Huy'), findsNothing);
      await tester.tap(find.textContaining('Cả đoàn'));
      await tester.pump();
      await tester.pump(const Duration(seconds: 1));
      expect(find.text('Định tâm'), findsOneWidget);
      runtime.setTripGroup(null);
      await tester.pump();
      expect(find.text('An'), findsNothing);
      await tester.pumpWidget(const SizedBox());
      runtime.dispose();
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
