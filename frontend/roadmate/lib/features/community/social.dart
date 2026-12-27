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
  const _TripPost(this.api, this.trip, this.refresh, {this.saved = false});
  final bool saved;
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
            padding: const EdgeInsets.fromLTRB(16, 0, 16, 4),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            trip['title'],
                            style: Theme.of(context).textTheme.titleLarge,
                          ),
                          const SizedBox(height: 4),
                          _Endpoints(trip['originName'], trip['destName']),
                          const SizedBox(height: 4),
                          Text(
                            _distance(trip),
                            style: Theme.of(context).textTheme.bodyMedium
                                ?.copyWith(fontWeight: FontWeight.w700),
                          ),
                        ],
                      ),
                    ),
                    if (trip['coverMediaUrl'] == null) ...[
                      const SizedBox(width: 8),
                      ClipRRect(
                        borderRadius: BorderRadius.circular(14),
                        child: SizedBox(
                          width: 86,
                          height: 104,
                          child: _Landscape(
                            scene: _sceneFor(trip),
                            compact: true,
                          ),
                        ),
                      ),
                    ],
                  ],
                ),
                const SizedBox(height: 10),
                if (trip['shareCaption'] != null)
                  Text(
                    trip['shareCaption'],
                    maxLines: 3,
                    overflow: TextOverflow.ellipsis,
                  ),
                _tagLine(trip),
                const Divider(height: 18),
                SizedBox(
                  width: double.infinity,
                  child: _TripActions(
                    api,
                    trip,
                    onRemove: saved ? refresh : null,
                    onComments: () async {
                      await _open(
                        context,
                        _Comments(
                          api,
                          '/public/trips/${trip['id']}',
                          trip['owner']['id'],
                        ),
                      );
                      refresh();
                    },
                  ),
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
            leading: person['avatarUrl'] == null
                ? _avatar(person)
                : IconButton(
                    tooltip: 'Xem ảnh đại diện',
                    onPressed: () => _viewAvatar(context, person['avatarUrl']),
                    icon: _avatar(person),
                  ),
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

class _TripActions extends StatefulWidget {
  const _TripActions(this.api, this.trip, {this.onComments, this.onRemove});
  final RoadMateApi api;
  final _Json trip;
  final VoidCallback? onComments, onRemove;

  @override
  State<_TripActions> createState() => _TripActionsState();
}

class _TripActionsState extends State<_TripActions> {
  bool busy = false;

  Future<void> interact(bool like) async {
    if (busy) return;
    final trip = widget.trip;
    final kind = like ? 'like' : 'bookmark';
    final key = like ? 'isLikedByMe' : 'isBookmarkedByMe';
    setState(() => busy = true);
    try {
      final result = await widget.api._request(
        trip[key] == true ? 'DELETE' : 'POST',
        '/public/trips/${trip['id']}/$kind',
      );
      trip[key] = result[like ? 'liked' : 'bookmarked'];
      trip['${kind}Count'] = result['${kind}Count'];
      if (mounted &&
          identical(trip, widget.trip) &&
          !like &&
          trip[key] == false) {
        widget.onRemove?.call();
      }
    } catch (e) {
      if (mounted) _notice(context, e);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final trip = widget.trip;
    final compact = widget.onComments != null;
    final scheme = Theme.of(context).colorScheme;
    Widget action(bool like) {
      final active = trip[like ? 'isLikedByMe' : 'isBookmarkedByMe'] == true;
      final icon = like
          ? (active ? Icons.favorite : Icons.favorite_border)
          : (active ? Icons.bookmark : Icons.bookmark_border);
      final label = like ? 'Thích' : 'Lưu';
      final count = trip[like ? 'likeCount' : 'bookmarkCount'] ?? 0;
      final onPressed = busy ? null : () => interact(like);
      if (!compact) {
        return OutlinedButton.icon(
          onPressed: onPressed,
          icon: Icon(icon),
          label: Text('$label · $count'),
        );
      }
      return Tooltip(
        message: active ? (like ? 'Bỏ thích' : 'Bỏ lưu') : label,
        child: TextButton.icon(
          style: TextButton.styleFrom(
            foregroundColor: active
                ? (like ? scheme.error : scheme.primary)
                : scheme.onSurfaceVariant,
          ),
          onPressed: onPressed,
          icon: Icon(icon, size: 21),
          label: Text('$count'),
        ),
      );
    }

    return Wrap(
      alignment: compact ? WrapAlignment.spaceBetween : WrapAlignment.start,
      spacing: 8,
      children: [
        action(true),
        if (compact)
          Tooltip(
            message: 'Bình luận',
            child: TextButton.icon(
              style: TextButton.styleFrom(
                foregroundColor: scheme.onSurfaceVariant,
              ),
              onPressed: widget.onComments,
              icon: const Icon(Icons.chat_bubble_outline, size: 19),
              label: Text('${trip['commentCount'] ?? 0}'),
            ),
          ),
        action(false),
      ],
    );
  }
}

class _PublicTrip extends StatelessWidget {
  const _PublicTrip(this.api, this.id);
  final RoadMateApi api;
  final String id;
  String get path => '/public/trips/$id';

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Chi tiết chuyến đi')),
    body: _Remote<_Json>(
      () async => await api._request('GET', path),
      (trip, refresh) => ListView(
        padding: const EdgeInsets.all(16),
        children: [
          _cover(trip['coverMediaUrl']),
          _rider(context, api, trip['owner']),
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
          _TripActions(api, trip),
          ListTile(
            leading: const Icon(Icons.collections),
            title: const Text('Kỷ niệm'),
            trailing: const Icon(Icons.chevron_right),
            onTap: () => _open(context, _MemoryList(api, '$path/memories')),
          ),
          ListTile(
            leading: const Icon(Icons.chat_bubble_outline),
            title: Text('Bình luận (${trip['commentCount']})'),
            trailing: const Icon(Icons.chevron_right),
            onTap: () async {
              await _open(context, _Comments(api, path, trip['owner']['id']));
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
                  await api._request(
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
