import 'dart:async';
import 'dart:convert';
import 'dart:typed_data';
import 'dart:ui' as ui;

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:image_picker/image_picker.dart';
import 'package:roadmate/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

typedef Json = Map<String, dynamic>;
RoadMateApi backend(Object? Function(String, http.Request) handle) =>
    RoadMateApi(
      MockClient((request) async {
        final result = handle('${request.method} ${request.url.path}', request);
        return http.Response.bytes(
          utf8.encode(jsonEncode(result)),
          200,
          headers: {'content-type': 'application/json'},
        );
      }),
      baseUrl: 'https://example.test/api/v1',
    );

Future<void> show(WidgetTester t, Widget page) async {
  t.view.physicalSize = const Size(360, 780);
  t.view.devicePixelRatio = 1;
  addTearDown(t.view.reset);
  await t.pumpWidget(MaterialApp(theme: RoadMateTheme.light(), home: page));
  await t.pumpAndSettle();
}

Future<void> tap(WidgetTester t, Finder finder) async {
  await t.ensureVisible(finder);
  await t.tap(finder);
  await t.pumpAndSettle();
}

class _Photos extends AvatarPhotos {
  Uint8List? selected;
  ImageSource? source;
  @override
  Future<Uint8List?> pick(ImageSource value) async {
    source = value;
    return selected;
  }
}

// Image codecs complete on the engine thread, outside the fake test clock.
Future<void> _pumpUntil(WidgetTester t, bool Function() ready) async {
  for (var i = 0; i < 100 && !ready(); i++) {
    await t.runAsync(
      () => Future<void>.delayed(const Duration(milliseconds: 10)),
    );
    await t.pump(const Duration(milliseconds: 30));
  }
  expect(ready(), isTrue);
  await t.pumpAndSettle();
}

void main() {
  setUp(() => SharedPreferences.setMockInitialValues({}));
  testWidgets('profile avatar can be viewed or removed without typing a URL', (
    t,
  ) async {
    String? avatar = 'https://example.test/old.jpg';
    var writes = 0;
    final api = backend((path, request) {
      if (path == 'GET /api/v1/emergency-contacts') return [];
      if (path == 'PUT /api/v1/me') {
        expect(jsonDecode(request.body)['avatarUrl'], '');
        writes++;
        avatar = null;
      }
      return {'id': 'u', 'name': 'Anh', 'avatarUrl': avatar};
    });
    await show(t, Scaffold(body: ProfilePage(api: api)));
    final photo = find.byTooltip('Thay đổi ảnh đại diện');
    await tap(t, photo);
    await tap(t, find.text('Xem ảnh đại diện'));
    expect(find.byType(InteractiveViewer), findsOneWidget);
    await t.pageBack();
    await t.pumpAndSettle();
    await tap(t, photo);
    await tap(t, find.text('Xoá ảnh đại diện'));
    await tap(t, find.text('Huỷ'));
    expect(writes, 0);
    await tap(t, photo);
    await tap(t, find.text('Xoá ảnh đại diện'));
    await tap(t, find.text('Xoá'));
    expect(writes, 1);
    await tap(t, photo);
    expect(find.text('Xem ảnh đại diện'), findsNothing);
    expect(find.text('Chọn ảnh từ thư viện'), findsOneWidget);
    await t.pumpWidget(const SizedBox());
    await show(
      t,
      PersonalInfoPage(api: api, me: const {'id': 'u', 'name': 'Anh'}),
    );
    expect(find.textContaining('Liên kết ảnh'), findsNothing);
    expect(photo, findsOneWidget);
  });

  testWidgets(
    'avatar selection can be cancelled and only publishes a confirmed square crop',
    (t) async {
      final photos = _Photos();
      Uint8List? uploaded;
      String? saved;
      String? shown;
      final api = backend((path, request) {
        expect(path, 'PUT /api/v1/me/avatar');
        expect(request.headers['X-Dev-Uid'], 'user1');
        uploaded = base64Decode(jsonDecode(request.body)['png']);
        saved = 'https://example.test/new.png';
        return {'avatarUrl': saved};
      });
      await show(
        t,
        Scaffold(
          body: Center(
            child: EditableAvatar(
              api: api,
              name: 'Anh',
              url: 'https://example.test/old.png',
              photos: photos,
              onChanged: (value) => shown = value,
            ),
          ),
        ),
      );
      Future<void> choose() async {
        await tap(t, find.byTooltip('Thay đổi ảnh đại diện'));
        await t.tap(find.text('Chọn ảnh từ thư viện'));
        await t.pump();
      }

      await choose();
      await t.pumpAndSettle();
      expect(photos.source, ImageSource.gallery);
      expect(uploaded, isNull);
      await tap(t, find.byTooltip('Thay đổi ảnh đại diện'));
      await tap(t, find.text('Chụp ảnh mới'));
      expect(photos.source, ImageSource.camera);
      expect(saved, isNull);
      photos.selected = await t.runAsync(() async {
        final image = await createTestImage(
          width: 128,
          height: 80,
          cache: false,
        );
        final data = await image.toByteData(format: ui.ImageByteFormat.png);
        image.dispose();
        return data!.buffer.asUint8List();
      });
      await choose();
      await _pumpUntil(
        t,
        () => find.text('Dùng ảnh này').evaluate().isNotEmpty,
      );
      await tap(t, find.text('Huỷ'));
      expect(uploaded, isNull);
      expect(saved, isNull);
      await choose();
      await _pumpUntil(
        t,
        () => find.text('Dùng ảnh này').evaluate().isNotEmpty,
      );
      await t.drag(find.byType(InteractiveViewer), const Offset(20, 0));
      await t.pumpAndSettle();
      await t.tap(find.text('Dùng ảnh này'));
      await _pumpUntil(t, () => shown != null);
      expect(saved, 'https://example.test/new.png');
      expect(shown, saved);
      final png = ByteData.sublistView(uploaded!);
      expect(png.getUint32(16), 512);
      expect(png.getUint32(20), 512);
    },
  );

  testWidgets(
    'a stalled avatar save releases the busy state after 25 seconds',
    (t) async {
      final stalled = Completer<http.Response>();
      final api = RoadMateApi(MockClient((_) => stalled.future));
      await show(
        t,
        Scaffold(
          body: EditableAvatar(
            api: api,
            name: 'Mai',
            url: 'https://example.test/old.png',
            onChanged: (_) =>
                fail('A timed out write cannot confirm a photo change'),
          ),
        ),
      );
      final photo = find.byTooltip('Thay đổi ảnh đại diện');
      await tap(t, photo);
      await tap(t, find.text('Xoá ảnh đại diện'));
      await t.tap(find.text('Xoá'));
      await t.pump();
      await t.pump(const Duration(seconds: 26));
      await t.pump(const Duration(milliseconds: 500));
      expect(find.textContaining('Chưa nhận được xác nhận'), findsOneWidget);
      await tap(t, photo);
      expect(find.text('Xem ảnh đại diện'), findsOneWidget);
      stalled.complete(http.Response('{}', 200));
      await t.pumpAndSettle();
    },
  );

  testWidgets('failed avatar removal keeps the previous photo', (t) async {
    final photos = _Photos();
    var changed = false;
    final api = RoadMateApi(
      MockClient((_) async => http.Response('{"detail":"Update failed"}', 409)),
      baseUrl: 'https://example.test/api/v1',
    );
    await show(
      t,
      Scaffold(
        body: Center(
          child: EditableAvatar(
            api: api,
            name: 'Mai',
            url: 'https://example.test/old.png',
            photos: photos,
            onChanged: (_) => changed = true,
          ),
        ),
      ),
    );
    await tap(t, find.byTooltip('Thay đổi ảnh đại diện'));
    await tap(t, find.text('Xoá ảnh đại diện'));
    await tap(t, find.text('Xoá'));
    expect(find.text('Update failed'), findsOneWidget);
    expect(changed, isFalse);
  });

  const summary = {
    'totalCount': 1,
    'packedCount': 0,
    'essentialMissingCount': 1,
    'readinessPercent': 0,
  };
  const gear = {
    'id': 'g',
    'category': 'medical',
    'name': 'Băng gạc',
    'isEssential': true,
    'quantity': 2,
    'ownerUserId': 'other',
    'status': 'needed',
  };
  testWidgets(
    'local chat thumbnail survives upload and signed URL rotation until deletion',
    (t) async {
      final bytes = (await t.runAsync(() async {
        final image = await createTestImage(
          width: 120,
          height: 90,
          cache: false,
        );
        final data = await image.toByteData(format: ui.ImageByteFormat.png);
        image.dispose();
        return data!.buffer.asUint8List();
      }))!;
      final uploaded = Completer<void>();
      var sent = false, deleted = false;
      var requests = 0;
      Json photo() => {
        'id': 'p',
        'type': 'image',
        'senderId': 'me',
        'createdAt': '2026-12-01T10:00:00Z',
        'isDeleted': deleted,
        if (!deleted)
          'mediaUrl': 'https://storage.test/group/photo?sig=$requests',
      };
      final api = RoadMateApi(
        MockClient((r) async {
          http.Response json(Object obj) => http.Response(jsonEncode(obj), 200);
          if (r.url.path.endsWith('/chat/upload-url')) {
            return json({
              'uploadUrl': 'https://storage.test/put',
              'method': 'PUT',
              'mediaPath': 'group/photo',
            });
          }
          if (r.method == 'PUT') {
            expect(r.bodyBytes, bytes);
            await uploaded.future;
            return http.Response('', 200);
          }
          if (r.method == 'POST') {
            expect(jsonDecode(r.body)['mediaPath'], 'group/photo');
            sent = true;
            return json(photo());
          }
          requests++;
          return json({
            'items': [if (sent) photo()],
          });
        }),
        baseUrl: 'http://x/api/v1',
      );
      await show(
        t,
        GroupChatPage(
          api: api,
          group: const {'id': 'a'},
          myUserId: 'me',
          pickPhoto: () async =>
              XFile.fromData(bytes, name: 'test.png', mimeType: 'image/png'),
        ),
      );
      await tap(t, find.byTooltip('Gửi ảnh'));
      expect(find.text('Đang gửi ảnh…'), findsOneWidget);
      expect(sent, isFalse);
      final local = t.widget<Image>(find.byType(Image)).image;
      uploaded.complete();
      await _pumpUntil(
        t,
        () => sent && find.byType(RawImage).evaluate().isNotEmpty,
      );
      expect(find.text('Đang gửi ảnh…'), findsNothing);
      final bubble = find.byType(Image);
      final rect = t.getRect(bubble);
      for (var i = 0; i < 2; i++) {
        await t.pump(const Duration(seconds: 4));
        await t.pumpAndSettle();
        expect(t.widget<Image>(bubble).image, same(local));
        expect(t.getRect(bubble), rect);
      }
      expect(requests, greaterThanOrEqualTo(3));
      deleted = true;
      await t.pump(const Duration(seconds: 4));
      await t.pumpAndSettle();
      expect(bubble, findsNothing);
      expect(find.text('Tin nhắn đã bị xoá'), findsOneWidget);
      await t.pumpWidget(const SizedBox());
    },
  );

  testWidgets(
    'received photo keeps its thumbnail across polling and opens the newest signed URL',
    (t) async {
      var calls = 0;
      String url(int n) => 'https://storage.test/received?signature=$n';
      final api = backend((path, r) {
        calls++;
        return {
          'items': [
            {
              'id': 'p',
              'type': 'image',
              'senderId': 'peer',
              'senderName': 'An',
              'createdAt': '2026-12-01T10:00:00Z',
              'mediaUrl': url(calls),
            },
          ],
        };
      });
      final image = await t.runAsync(
        () => createTestImage(width: 120, height: 90, cache: false),
      );
      final provider = ResizeImage(
        NetworkImage(url(1)),
        width: 600,
        height: 480,
        policy: ResizeImagePolicy.fit,
      );
      final key = await provider.obtainKey(ImageConfiguration.empty);
      imageCache.putIfAbsent(
        key,
        () => OneFrameImageStreamCompleter(
          Future.value(ImageInfo(image: image!)),
        ),
      );
      addTearDown(() => imageCache.evict(key));
      await show(
        t,
        GroupChatPage(api: api, group: const {'id': 'a'}, myUserId: 'me'),
      );
      final bubble = find.byType(Image);
      final first = t.widget<Image>(bubble).image;
      expect(find.byType(RawImage), findsOneWidget);
      await t.pump(const Duration(seconds: 4));
      await t.pumpAndSettle();
      expect(calls, 2);
      expect(t.widget<Image>(bubble).image, same(first));
      expect(find.byType(RawImage), findsOneWidget);
      await t.tap(bubble);
      await t.pump(const Duration(milliseconds: 350));
      await t.pumpAndSettle();
      expect(t.widget<Image>(find.byType(Image)).image, NetworkImage(url(2)));
      await t.pumpWidget(const SizedBox());
    },
  );

  testWidgets(
    'inventory category rows have space and the choice applies to filter and bulk add',
    (t) async {
      Json? added;
      final api = backend((path, request) {
        if (path.endsWith('/bulk')) {
          added = jsonDecode(request.body);
          return {'addedCount': 1, 'skippedDuplicateCount': 0};
        }
        return {
          'personalItems': [
            gear,
            {...gear, 'id': 'h', 'category': 'bike_tools', 'name': 'Bơm'},
          ],
          'summary': summary,
        };
      });
      await show(t, InventoryPage(api: api, tripId: 't'));
      await tap(t, find.textContaining('Bộ lọc'));
      await tap(t, find.widgetWithText(InputDecorator, 'Danh mục'));
      final tools = find.widgetWithText(ListTile, 'Dụng cụ xe');
      final rain = find.widgetWithText(ListTile, 'Chống mưa, nắng');
      expect(t.getSize(tools).height, greaterThanOrEqualTo(56));
      expect(
        t.getTopLeft(rain).dy - t.getBottomLeft(tools).dy,
        greaterThanOrEqualTo(8),
      );
      await tap(t, find.widgetWithText(ListTile, 'Y tế'));
      expect(find.textContaining('Băng gạc'), findsOneWidget);
      expect(find.textContaining('Bơm'), findsNothing);
      await tap(t, find.byTooltip('Thêm nhiều'));
      await tap(
        t,
        find.descendant(
          of: find.byType(AlertDialog),
          matching: find.widgetWithText(InputDecorator, 'Danh mục'),
        ),
      );
      await tap(t, find.widgetWithText(ListTile, 'Chống mưa, nắng'));
      await t.enterText(find.byType(TextFormField).last, 'Áo mưa');
      await tap(
        t,
        find.descendant(
          of: find.byType(AlertDialog),
          matching: find.text('Thêm'),
        ),
      );
      expect(added?['items'].single['category'], 'rain_weather');
    },
  );

  testWidgets('packing changes status and reloads readiness', (t) async {
    var packed = false;
    final api = backend((path, request) {
      if (path == 'PATCH /api/v1/inventory/g') {
        packed = jsonDecode(request.body)['status'] == 'packed';
        return {};
      }
      return {
        'personalItems': [
          {...gear, if (packed) 'status': 'packed'},
        ],
        'summary': {...summary, if (packed) 'readinessPercent': 100},
      };
    });
    await show(t, InventoryPage(api: api, tripId: 't'));
    expect(find.textContaining('Băng gạc'), findsOneWidget);
    await tap(t, find.byType(Checkbox));
    expect(packed, isTrue);
    expect(find.text('100% sẵn sàng'), findsOneWidget);
  });
  testWidgets(
    'a group member can claim an unassigned item but cannot edit it',
    (t) async {
      bool claimed = false;
      final api = backend((path, request) {
        if (path == 'GET /api/v1/me') return {'id': 'me'};
        if (path == 'GET /api/v1/groups/a') {
          return {
            'leaderId': 'other',
            'members': [
              {'userId': 'me', 'name': 'Phát'},
            ],
          };
        }
        if (path == 'POST /api/v1/inventory/g/claim') {
          claimed = true;
          return {};
        }
        return {
          'groupId': 'a',
          'items': [
            {...gear, if (claimed) 'assignedToUserId': 'me'},
          ],
          'summary': summary,
        };
      });
      await show(t, InventoryPage(api: api, groupId: 'a'));
      expect(t.widget<Checkbox>(find.byType(Checkbox)).onChanged, isNull);
      await tap(t, find.byIcon(Icons.more_vert));
      expect(find.text('Xoá'), findsNothing);
      await tap(t, find.text('Nhận mang'));
      expect(claimed, isTrue);
      expect(t.widget<Checkbox>(find.byType(Checkbox)).onChanged, isNotNull);
    },
  );
  testWidgets(
    'template applies to personal scope and shows skipped duplicates',
    (t) async {
      Json? body;
      final api = backend((path, request) {
        if (path == 'GET /api/v1/inventory/templates') {
          return [
            {
              'key': 'rain',
              'name': 'Mùa mưa',
              'description': 'Đồ đi mưa',
              'items': [gear],
            },
          ];
        }
        if (path == 'POST /api/v1/trips/t/inventory/apply-template') {
          body = jsonDecode(request.body);
          return {'addedCount': 1, 'skippedDuplicateCount': 2};
        }
        return {'personalItems': [], 'summary': summary};
      });
      await show(t, InventoryPage(api: api, tripId: 't'));
      await tap(t, find.text('Dùng mẫu'));
      await tap(
        t,
        find.descendant(
          of: find.byType(AlertDialog),
          matching: find.text('Thêm'),
        ),
      );
      expect(body, {'templateKey': 'rain', 'scope': 'personal'});
      expect(find.textContaining('Bỏ qua 2'), findsOneWidget);
    },
  );
  const trip = {
    'id': 't',
    'title': 'Về miền Tây',
    'originName': 'Sài Gòn',
    'destName': 'Cần Thơ',
    'distanceKm': 166,
    'etaMinutes': 210,
    'owner': {'name': 'Minh', 'id': 'u'},
    'likeCount': 0,
    'bookmarkCount': 0,
    'commentCount': 0,
    'isLikedByMe': false,
    'isBookmarkedByMe': false,
    'tags': ['tour'],
  };
  testWidgets(
    'feed actions update likes and saved trips without opening a detail page',
    (t) async {
      var saved = false, liked = false;
      final api = backend((path, request) {
        switch (path) {
          case 'POST /api/v1/public/trips/t/like':
            liked = true;
            return {'liked': true, 'likeCount': 1};
          case 'POST /api/v1/public/trips/t/bookmark':
          case 'DELETE /api/v1/public/trips/t/bookmark':
            saved = request.method == 'POST';
            return {'bookmarked': saved, 'bookmarkCount': saved ? 1 : 0};
          case 'GET /api/v1/feed/trips':
          case 'GET /api/v1/me/bookmarks':
            return {
              'items': [
                if (saved || path.endsWith('/feed/trips'))
                  {
                    ...trip,
                    'isBookmarkedByMe': saved,
                    'bookmarkCount': saved ? 1 : 0,
                  },
              ],
            };
          default:
            return {'items': []};
        }
      });
      await show(t, CommunityPage(api: api));
      await tap(t, find.byTooltip('Thích'));
      expect(liked, isTrue);
      expect(find.byTooltip('Bỏ thích'), findsOneWidget);
      await tap(t, find.byTooltip('Lưu'));
      expect(saved, isTrue);
      await tap(t, find.text('Đã lưu'));
      await tap(t, find.byTooltip('Bỏ lưu'));
      expect(saved, isFalse);
      expect(find.text('Lưu chuyến đi để xem lại tại đây.'), findsOneWidget);
    },
  );

  testWidgets('community loads a second page and likes a public trip', (
    t,
  ) async {
    bool liked = false, loadedMore = false;
    final api = backend((path, request) {
      if (path == 'GET /api/v1/feed/trips') {
        if (request.url.queryParameters['cursor'] == 'a+/=') {
          loadedMore = true;
          return {
            'items': [
              trip,
              {...trip, 'title': 'Miền Đông', 'id': 'b'},
            ],
            'hasMore': false,
          };
        }
        return {
          'items': [trip],
          'nextCursor': 'a+/=',
          'hasMore': true,
        };
      }
      if (path == 'GET /api/v1/public/trips/t') {
        return {
          ...trip,
          'origin': {'name': 'Sài Gòn'},
          'destination': {'name': 'Cần Thơ'},
        };
      }
      if (path == 'POST /api/v1/public/trips/t/like') {
        liked = true;
        return {'liked': true, 'likeCount': 1};
      }
      return {'items': []};
    });
    await show(t, CommunityPage(api: api));
    await tap(t, find.text('Xem thêm'));
    expect(loadedMore, isTrue);
    expect(find.text('Về miền Tây'), findsOneWidget);
    await tap(t, find.text('Về miền Tây'));
    await tap(t, find.text('Thích · 0'));
    expect(liked, isTrue);
    expect(find.text('Thích · 1'), findsOneWidget);
  });
  testWidgets('double tap likes immediately and rolls back on rejection', (
    t,
  ) async {
    final response = Completer<http.Response>();
    var requests = 0;
    final api = RoadMateApi(
      MockClient((r) async {
        if (r.url.path.endsWith('/like')) {
          requests++;
          return response.future;
        }
        return http.Response.bytes(
          utf8.encode(
            jsonEncode({
              'items': [trip],
            }),
          ),
          200,
        );
      }),
      baseUrl: 'https://example.test/api/v1',
    );
    await show(t, CommunityPage(api: api));
    final card = find
        .ancestor(of: find.text('Về miền Tây'), matching: find.byType(Card))
        .first;
    final position = t.getTopLeft(card) + const Offset(100, 120);
    await t.tapAt(position);
    await t.pump(const Duration(milliseconds: 60));
    await t.tapAt(position);
    await t.pump();
    expect(requests, 1);
    expect(find.byTooltip('Bỏ thích'), findsOneWidget);
    await t.tap(find.byTooltip('Bỏ thích'));
    expect(requests, 1);
    response.complete(http.Response('{}', 500));
    await t.pumpAndSettle();
    expect(find.byTooltip('Thích'), findsOneWidget);
  });

  testWidgets(
    'reply stays inline, survives failed send and updates feed count',
    (t) async {
      var sent = false;
      var attempts = 0;
      const comment = {
        'id': 'c',
        'author': {'id': 'u', 'name': 'Minh'},
        'content': 'Đi cùng nhé',
      };
      final api = backend((path, r) {
        switch (path) {
          case 'GET /api/v1/feed/trips':
            return {
              'items': [trip],
            };
          case 'GET /api/v1/me':
            return {'id': 'me'};
          case 'GET /api/v1/public/trips/t/comments':
            if (r.url.queryParameters['parentId'] == 'c') {
              return {
                'items': [
                  if (sent)
                    {
                      ...comment,
                      'id': 'reply',
                      'parentCommentId': 'c',
                      'content': 'Đồng ý',
                    },
                ],
              };
            }
            return {
              'items': [comment],
            };
          case 'POST /api/v1/public/trips/t/comments':
            expect(jsonDecode(r.body), {
              'content': 'Đồng ý',
              'parentCommentId': 'c',
            });
            if (++attempts == 1) throw Exception('offline');
            sent = true;
            return {};
          case 'GET /api/v1/public/trips/t':
            return {...trip, 'commentCount': 2};
          default:
            return {};
        }
      });
      await show(t, CommunityPage(api: api));
      await tap(t, find.byTooltip('Bình luận'));
      await tap(t, find.text('Trả lời'));
      await t.enterText(find.byType(TextField).last, 'Đồng ý');
      await tap(t, find.byTooltip('Gửi'));
      expect(sent, false);
      expect(find.text('Đồng ý'), findsOneWidget);
      await tap(t, find.byTooltip('Gửi'));
      expect(sent, true);
      expect(find.text('Đồng ý'), findsOneWidget);
      expect(find.text('Ẩn phản hồi'), findsOneWidget);
      await tap(t, find.byTooltip('Đóng'));
      expect(find.text('2'), findsOneWidget);
      expect(find.text('Về miền Tây'), findsOneWidget);
    },
  );

  testWidgets('copy a route from the feed and keep sorting when returning', (
    t,
  ) async {
    String? sort;
    Json? cloned;
    final api = backend((path, r) {
      if (path == 'GET /api/v1/feed/trips') {
        sort = r.url.queryParameters['sort'];
        return {
          'items': [trip],
        };
      }
      if (path == 'POST /api/v1/public/trips/t/clone') {
        cloned = jsonDecode(r.body);
      }
      return {};
    });
    await show(t, CommunityPage(api: api));
    await tap(t, find.text('Phổ biến'));
    expect(sort, 'popular');
    await tap(t, find.text('Lưu thành chuyến đi'));
    await t.enterText(find.byType(TextField).last, 'Chuyến sau');
    await tap(t, find.text('Tạo bản nháp'));
    expect(cloned, {'title': 'Chuyến sau'});
    expect(find.text('Về miền Tây'), findsOneWidget);
  });

  testWidgets(
    'swiping the post gallery opens the selected photo in fullscreen',
    (t) async {
      const cover = 'https://example.test/one.jpg';
      final api = backend(
        (path, r) => {
          'items': [
            {
              ...trip,
              'coverMediaUrl': cover,
              'photoUrls': [cover, 'https://example.test/two.jpg'],
            },
          ],
        },
      );
      await show(t, CommunityPage(api: api));
      expect(find.text('1 / 2'), findsOneWidget);
      final gallery = find.byType(PageView).last;
      await t.drag(gallery, const Offset(-275, 0));
      await t.pumpAndSettle();
      expect(find.text('2 / 2'), findsOneWidget);
      await t.tap(gallery);
      // Wait out the double-tap recognizer before settling the route transition.
      await t.pump(const Duration(milliseconds: 350));
      await t.pumpAndSettle();
      expect(find.byType(InteractiveViewer), findsWidgets);
      expect(find.text('2 / 2'), findsOneWidget);
      await tap(t, find.byTooltip('Đóng'));
      expect(find.text('2 / 2'), findsOneWidget);
    },
  );

  testWidgets('journal sharing preserves existing owner metadata', (t) async {
    Json? saved;
    final api = backend((path, request) {
      if (path == 'PUT /api/v1/trips/t/visibility') {
        saved = jsonDecode(request.body);
        return {};
      }
      return {
        'id': 't',
        'title': 'Đà Lạt',
        'status': 'finished',
        'visibility': 'public',
        'shareCaption': 'Đi thôi',
        'coverMediaPath': 'owned/photo.jpg',
        'tags': ['tour'],
        'days': [],
      };
    });
    await show(t, JournalDetailPage(api: api, tripId: 't'));
    await tap(t, find.byTooltip('Tuỳ chọn nhật ký'));
    await tap(t, find.text('Chia sẻ lên cộng đồng'));
    await tap(t, find.text('Lưu'));
    expect(saved, {
      'visibility': 'public',
      'shareCaption': 'Đi thôi',
      'coverMediaPath': 'owned/photo.jpg',
      'tags': ['tour'],
    });
  });
  testWidgets('public groups submit and withdraw requests', (t) async {
    const group = {
      'id': 'a',
      'name': 'Đoàn biển',
      'status': 'open',
      'pace': 'chill',
      'slotsLeft': 1,
      'maxMembers': 8,
      'requiresApproval': true,
      'leader': {'id': 'l', 'name': 'Lan'},
      'routePreview': {'originName': 'Phan Thiết', 'destName': 'Nha Trang'},
    };
    bool pending = false;
    final api = backend((path, request) {
      if (path == 'GET /api/v1/groups/public') {
        return {
          'items': [group],
        };
      }
      if (path == 'GET /api/v1/groups/a/public') {
        return {
          ...group,
          'callerJoinStatus': pending ? 'pending' : 'none',
          'callerPendingRequestId': pending ? 'j' : null,
        };
      }
      if (path == 'POST /api/v1/groups/a/join-requests') pending = true;
      if (path == 'DELETE /api/v1/groups/a/join-requests/j') pending = false;
      return {};
    });
    await show(t, CommunityPage(api: api, groups: true));
    await tap(t, find.text('Đoàn biển'));
    await tap(t, find.text('Xin tham gia'));
    await tap(t, find.text('Gửi yêu cầu'));
    expect(pending, isTrue);
    await tap(t, find.text('Rút yêu cầu'));
    await tap(
      t,
      find.descendant(
        of: find.byType(AlertDialog),
        matching: find.text('Rút yêu cầu'),
      ),
    );
    expect(pending, isFalse);
  });
}
