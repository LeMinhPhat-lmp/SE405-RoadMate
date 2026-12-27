part of '../../main.dart';

Future<void> _publish(
  BuildContext context,
  RoadMateApi api,
  _Json trip,
  VoidCallback reload,
) async {
  String visibility = trip['visibility'] ?? 'private',
      caption = trip['shareCaption'] ?? '',
      tags = _joined(trip['tags'] ?? [], ', ');
  String? cover = trip['coverMediaPath'];
  XFile? photo;
  final ok = await _editor(
    context,
    'Chia sẻ chuyến đi',
    (update) => [
      _choice('Ai có thể xem?', visibility, {
        'private': 'Chỉ mình tôi',
        if (trip['visibility'] == 'followers')
          'followers': 'Người theo dõi (chưa hỗ trợ)',
        'public': 'Cộng đồng',
      }, (v) => update(() => visibility = v)),
      if (visibility != 'private')
        const Text(
          'Người xem sẽ thấy cả lộ trình, điểm dừng và toàn bộ kỷ niệm, bao gồm ảnh, video và vị trí. Hãy kiểm tra nhật ký trước khi chia sẻ.',
        ),
      _field('Lời giới thiệu', caption, (s) => caption = s, lines: 3),
      _field('Thẻ, cách nhau bằng dấu phẩy', tags, (s) => tags = s),
      _CoverPicker(
        photo,
        cover != null,
        (file) => update(() {
          photo = file;
          cover = null;
        }),
      ),
    ],
    () async {
      if (photo != null) {
        cover = await api.uploadFile(
          '/trips/${trip['id']}/media/upload-url',
          photo!,
          kind: 'photo',
        );
        photo = null;
      }
      await api._request(
        'PUT',
        '/trips/${trip['id']}/visibility',
        body: {
          'visibility': visibility,
          'shareCaption': caption,
          'coverMediaPath': cover,
          'tags': _tags(tags),
        },
      );
    },
  );
  if (ok && context.mounted) {
    reload();
    _notice(context, 'Đã lưu chế độ chia sẻ');
  }
}

class _TripPost extends StatelessWidget {
  const _TripPost(this.api, this.trip, this.refresh);
  final RoadMateApi api;
  final _Json trip;
  final VoidCallback refresh;
  @override
  Widget build(BuildContext context) => Card(
    clipBehavior: Clip.antiAlias,
    child: InkWell(
      onTap: () async {
        await _open(context, _PublicTrip(api, trip['id']));
        refresh();
      },
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          _cover(trip['coverMediaUrl']),
          _rider(context, api, trip['owner']),
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 0, 16, 16),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  trip['title'],
                  style: Theme.of(context).textTheme.titleLarge,
                ),
                Text('${trip['originName']} → ${trip['destName']}'),
                Text(_distance(trip)),
                if (trip['shareCaption'] != null)
                  Text(
                    trip['shareCaption'],
                    maxLines: 3,
                    overflow: TextOverflow.ellipsis,
                  ),
                _tagLine(trip),
                const SizedBox(height: 8),
                Row(
                  children: [
                    Icon(
                      trip['isLikedByMe'] == true
                          ? Icons.favorite
                          : Icons.favorite_border,
                      size: 19,
                    ),
                    Text(' ${trip['likeCount']}     '),
                    const Icon(Icons.chat_bubble_outline, size: 18),
                    Text(' ${trip['commentCount']}'),
                    const Spacer(),
                    Icon(
                      trip['isBookmarkedByMe'] == true
                          ? Icons.bookmark
                          : Icons.bookmark_border,
                      size: 20,
                    ),
                    Text(' ${trip['bookmarkCount']}'),
                  ],
                ),
              ],
            ),
          ),
        ],
      ),
    ),
  );
}

class _RiderProfile extends StatelessWidget {
  const _RiderProfile(this.api, this.id);
  final RoadMateApi api;
  final String id;
  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Hồ sơ công khai')),
    body: _Remote<_Json>(() async => await api._request('GET', '/users/$id'), (
      person,
      _,
    ) {
      final stats = person['stats'];
      return Column(
        children: [
          ListTile(
            leading: _avatar(person),
            title: Text(person['name']),
            subtitle: Text(
              _joined([
                person['vehicleType'],
                '${stats['publicTripCount']} chuyến',
                formatKm(asDouble(stats['totalPublicDistanceKm'])),
                '${stats['totalLikesReceived']} lượt thích',
                '${stats['totalClonesReceived']} lượt sao chép',
              ]),
            ),
          ),
          Expanded(
            child: _PagedList(
              api,
              '/users/$id/trips',
              (t, r) => _TripPost(api, t, r),
            ),
          ),
        ],
      );
    }),
  );
}

class _PublicTrip extends StatefulWidget {
  const _PublicTrip(this.api, this.id);
  final RoadMateApi api;
  final String id;
  @override
  State<_PublicTrip> createState() => _PublicTripState();
}

class _PublicTripState extends State<_PublicTrip> {
  String get path => '/public/trips/${widget.id}';
  bool busy = false;
  Future<void> interact(_Json trip, String kind) async {
    final like = kind == 'like';
    final key = like ? 'isLikedByMe' : 'isBookmarkedByMe';
    setState(() => busy = true);
    try {
      final response = await widget.api._request(
        trip[key] == true ? 'DELETE' : 'POST',
        '$path/$kind',
      );
      trip[key] = response[like ? 'liked' : 'bookmarked'];
      trip['${kind}Count'] = response['${kind}Count'];
    } catch (e) {
      if (mounted) _notice(context, e);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Chi tiết chuyến đi')),
    body: _Remote<_Json>(
      () async => await widget.api._request('GET', path),
      (trip, refresh) => ListView(
        padding: const EdgeInsets.all(16),
        children: [
          _cover(trip['coverMediaUrl']),
          _rider(context, widget.api, trip['owner']),
          Text(trip['title'], style: Theme.of(context).textTheme.headlineSmall),
          if (trip['shareCaption'] != null) Text(trip['shareCaption']),
          _tagLine(trip),
          if (trip['plannedPolyline'] != null)
            _RoutePreview(trip['plannedPolyline']),
          Text(_distance(trip), style: Theme.of(context).textTheme.titleMedium),
          for (final point in [
            trip['origin'],
            ..._rows(trip['waypoints']),
            trip['destination'],
          ])
            ListTile(
              dense: true,
              contentPadding: EdgeInsets.zero,
              leading: const Icon(Icons.trip_origin),
              title: Text(point['name']),
            ),
          Wrap(
            spacing: 8,
            children: [
              for (final like in [true, false])
                OutlinedButton.icon(
                  onPressed: busy
                      ? null
                      : () => interact(trip, like ? 'like' : 'bookmark'),
                  icon: Icon(
                    like
                        ? (trip['isLikedByMe']
                              ? Icons.favorite
                              : Icons.favorite_border)
                        : (trip['isBookmarkedByMe']
                              ? Icons.bookmark
                              : Icons.bookmark_border),
                  ),
                  label: Text(
                    like
                        ? 'Thích · ${trip['likeCount']}'
                        : 'Lưu · ${trip['bookmarkCount']}',
                  ),
                ),
            ],
          ),
          ListTile(
            leading: const Icon(Icons.collections),
            title: const Text('Kỷ niệm'),
            trailing: const Icon(Icons.chevron_right),
            onTap: () =>
                _open(context, _MemoryList(widget.api, '$path/memories')),
          ),
          ListTile(
            leading: const Icon(Icons.chat_bubble_outline),
            title: Text('Bình luận (${trip['commentCount']})'),
            trailing: const Icon(Icons.chevron_right),
            onTap: () async {
              await _open(
                context,
                _Comments(widget.api, path, trip['owner']['id']),
              );
              refresh();
            },
          ),
          FilledButton.icon(
            icon: const Icon(Icons.copy),
            label: const Text('Sao chép thành chuyến nháp'),
            onPressed: () async {
              String title = trip['title'];
              final ok = await _editor(
                context,
                'Sao chép cung đường',
                (_) => [_field('Tên chuyến', title, (v) => title = v)],
                () async {
                  await widget.api._request(
                    'POST',
                    '$path/clone',
                    body: {'title': title},
                  );
                },
                action: 'Tạo bản nháp',
              );
              if (ok && context.mounted) {
                _notice(context, 'Đã lưu bản nháp trong Chuyến đi');
              }
            },
          ),
        ],
      ),
    ),
  );
}

class _Comments extends StatelessWidget {
  const _Comments(this.api, this.path, this.owner, {this.parent});
  final RoadMateApi api;
  final String path, owner;
  final _Json? parent;
  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: Text(parent == null ? 'Bình luận' : 'Phản hồi')),
    body: _Remote<_Json>(
      api.getMe,
      (me, refresh) => Column(
        children: [
          if (parent != null)
            ListTile(
              title: Text(parent!['author']['name']),
              subtitle: Text(
                parent!['content'],
                maxLines: 3,
                overflow: TextOverflow.ellipsis,
              ),
            ),
          Expanded(
            child: _PagedList(api, '$path/comments', (item, reload) {
              final author = item['author'];
              return Card(
                child: ListTile(
                  leading: _avatar(author),
                  title: Text(author['name']),
                  subtitle: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(item['content']),
                      if (parent == null)
                        TextButton(
                          onPressed: () => _open(
                            context,
                            _Comments(api, path, owner, parent: item),
                          ),
                          child: const Text('Xem và trả lời'),
                        ),
                    ],
                  ),
                  trailing: me['id'] != owner && me['id'] != author['id']
                      ? null
                      : IconButton(
                          icon: const Icon(Icons.delete_outline),
                          tooltip: 'Xoá bình luận',
                          onPressed: () async {
                            if (!await _confirm(
                              context,
                              'Xoá bình luận?',
                              'Xoá',
                            )) {
                              return;
                            }
                            try {
                              await api._request(
                                'DELETE',
                                '$path/comments/${item['id']}',
                              );
                              reload();
                            } catch (e) {
                              if (context.mounted) _notice(context, e);
                            }
                          },
                        ),
                ),
              );
            }, params: {'parentId': parent?['id']}),
          ),
          SafeArea(
            child: FilledButton.icon(
              onPressed: () async {
                var content = '';
                final sent = await _editor(
                  context,
                  'Viết bình luận',
                  (_) => [
                    _field('Nội dung', content, (v) => content = v, lines: 3),
                  ],
                  () async {
                    if (content.isEmpty) throw 'Nhập nội dung';
                    await api._request(
                      'POST',
                      '$path/comments',
                      body: {
                        'content': content,
                        'parentCommentId': parent?['id'],
                      },
                    );
                  },
                  action: 'Gửi',
                );
                if (sent) refresh();
              },
              icon: const Icon(Icons.add_comment_outlined),
              label: Text(parent == null ? 'Bình luận' : 'Trả lời'),
            ),
          ),
        ],
      ),
    ),
  );
}
