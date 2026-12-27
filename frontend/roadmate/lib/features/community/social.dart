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
    api._socialChange.value = {'id': trip['id'], 'visibility': visibility};
    reload();
    _notice(context, 'Đã lưu chế độ chia sẻ');
  }
}

Future<void> _cloneRoute(
  BuildContext context,
  RoadMateApi api,
  _Json trip,
) async {
  String title = trip['title'];
  final ok = await _editor(
    context,
    'Sao chép cung đường',
    (_) => [_field('Tên chuyến', title, (v) => title = v)],
    () async {
      if (title.trim().isEmpty) throw 'Nhập tên chuyến';
      await api._request(
        'POST',
        '/public/trips/${trip['id']}/clone',
        body: {'title': title},
      );
    },
    action: 'Tạo bản nháp',
  );
  if (ok && context.mounted) {
    HapticFeedback.lightImpact();
    _notice(context, 'Đã lưu bản nháp trong Chuyến đi');
  }
}

class _TripPost extends StatefulWidget {
  const _TripPost(this.api, this.trip, {this.detail = false});
  final RoadMateApi api;
  final _Json trip;
  final bool detail;
  @override
  State<_TripPost> createState() => _TripPostState();
}

class _TripPostState extends State<_TripPost>
    with SingleTickerProviderStateMixin {
  final pending = <String>{};
  late final pulse = AnimationController(
    vsync: this,
    duration: const Duration(milliseconds: 650),
  );
  _Json get trip => widget.trip;
  String get path => '/public/trips/${trip['id']}';

  @override
  void dispose() {
    pulse.dispose();
    super.dispose();
  }

  Future<void> _toggle(bool like) async {
    final kind = like ? 'like' : 'bookmark';
    if (!pending.add(kind)) return;
    final key = like ? 'isLikedByMe' : 'isBookmarkedByMe';
    final count = '${kind}Count';
    final active = trip[key] == true;
    final oldCount = trip[count] ?? 0;
    final target = trip;
    setState(() {
      target[key] = !active;
      target[count] = math.max(0, (oldCount as int) + (active ? -1 : 1));
    });
    HapticFeedback.selectionClick();
    try {
      final result = await api._request(
        active ? 'DELETE' : 'POST',
        '$path/$kind',
      );
      target[key] = result[like ? 'liked' : 'bookmarked'];
      target[count] = result[count];
      _notify(target, [key, count]);
    } catch (e) {
      target[key] = active;
      target[count] = oldCount;
      if (mounted) _notice(context, e);
    } finally {
      pending.remove(kind);
      if (mounted) setState(() {});
    }
  }

  void _notify(_Json changed, List<String> keys) {
    api._socialChange.value = {
      'id': changed['id'],
      for (final k in keys) k: changed[k],
    };
  }

  late final api = widget.api;
  Future<void> _comments() async {
    final changed = await _showComments(context, api, trip);
    if (!changed || !mounted) return;
    try {
      final data = await api._request('GET', path);
      if (!mounted) return;
      setState(() => trip['commentCount'] = data['commentCount']);
      _notify(trip, ['commentCount']);
    } catch (e) {
      if (mounted) _notice(context, e);
    }
  }

  Widget _action(bool like) {
    final active = trip[like ? 'isLikedByMe' : 'isBookmarkedByMe'] == true;
    final label = like ? 'Thích' : 'Lưu';
    final count = trip[like ? 'likeCount' : 'bookmarkCount'] ?? 0;
    final colors = Theme.of(context).colorScheme;
    return Tooltip(
      message: active ? (like ? 'Bỏ thích' : 'Bỏ lưu') : label,
      child: TextButton.icon(
        style: TextButton.styleFrom(
          foregroundColor: active
              ? (like ? colors.error : colors.primary)
              : colors.onSurfaceVariant,
          padding: const EdgeInsets.symmetric(horizontal: 8),
        ),
        onPressed: () => _toggle(like),
        icon: AnimatedSwitcher(
          duration: const Duration(milliseconds: 200),
          transitionBuilder: (child, animation) =>
              ScaleTransition(scale: animation, child: child),
          child: Icon(
            like
                ? (active ? Icons.favorite : Icons.favorite_border)
                : (active ? Icons.bookmark : Icons.bookmark_border),
            key: ValueKey(active),
            size: 23,
          ),
        ),
        label: Text(widget.detail ? '$label · $count' : '$count'),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final detail = widget.detail;
    void open() => _open(context, _PublicTrip(api, trip['id']));
    final body = Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        _rider(
          context,
          api,
          trip['owner'],
          time: _elapsed(trip['publishedAt']),
        ),
        GestureDetector(
          onTap: detail ? null : open,
          onDoubleTap: () {
            if (trip['isLikedByMe'] != true) unawaited(_toggle(true));
            if (!MediaQuery.disableAnimationsOf(context)) {
              pulse.forward(from: 0);
            }
          },
          child: Stack(
            alignment: Alignment.center,
            children: [
              _PostMedia(trip),
              Positioned.fill(
                child: IgnorePointer(
                  child: AnimatedBuilder(
                    animation: pulse,
                    builder: (_, child) {
                      final t = pulse.value;
                      return Opacity(
                        opacity: math.min(1, math.min(t * 8, (1 - t) * 3)),
                        child: Transform.scale(
                          scale: .8 + .45 * math.sin(t * math.pi),
                          child: child,
                        ),
                      );
                    },
                    child: const Icon(
                      Icons.favorite,
                      size: 78,
                      color: Colors.white,
                      shadows: [Shadow(color: Colors.black38, blurRadius: 14)],
                    ),
                  ),
                ),
              ),
            ],
          ),
        ),
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: 8),
          child: Wrap(
            alignment: WrapAlignment.spaceBetween,
            crossAxisAlignment: WrapCrossAlignment.center,
            children: [
              _action(true),
              Tooltip(
                message: 'Bình luận',
                child: TextButton.icon(
                  onPressed: _comments,
                  icon: const Icon(Icons.chat_bubble_outline, size: 20),
                  label: Text(
                    detail
                        ? 'Bình luận (${trip['commentCount'] ?? 0})'
                        : '${trip['commentCount'] ?? 0}',
                  ),
                ),
              ),
              _action(false),
            ],
          ),
        ),
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 0, 16, 14),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(trip['title'], style: theme.textTheme.titleLarge),
              const SizedBox(height: 5),
              Row(
                children: [
                  Icon(
                    Icons.route_rounded,
                    color: theme.colorScheme.primary,
                    size: 17,
                  ),
                  const SizedBox(width: 6),
                  Expanded(
                    child: Text(
                      _distance(trip),
                      style: theme.textTheme.titleMedium?.copyWith(
                        color: theme.colorScheme.primary,
                      ),
                    ),
                  ),
                ],
              ),
              if (!detail)
                Wrap(
                  crossAxisAlignment: WrapCrossAlignment.center,
                  spacing: 6,
                  children: [
                    Text(trip['originName'] ?? ''),
                    const Icon(Icons.arrow_forward_rounded, size: 16),
                    Text(trip['destName'] ?? ''),
                  ],
                ),
              if (_joined([trip['shareCaption']]).isNotEmpty)
                Padding(
                  padding: const EdgeInsets.only(top: 8),
                  child: Text(
                    trip['shareCaption'],
                    maxLines: detail ? null : 3,
                    overflow: detail ? null : TextOverflow.ellipsis,
                  ),
                ),
              _tagLine(trip),
              if (!detail) ...[
                const SizedBox(height: 10),
                SizedBox(
                  width: double.infinity,
                  child: FilledButton.tonalIcon(
                    onPressed: () => _cloneRoute(context, api, trip),
                    icon: const Icon(Icons.add_road),
                    label: const Text('Lưu thành chuyến đi'),
                  ),
                ),
              ],
            ],
          ),
        ),
      ],
    );
    if (detail) return body;
    return Card(
      clipBehavior: Clip.antiAlias,
      child: InkWell(onTap: open, child: body),
    );
  }
}

class _PublicTrip extends StatelessWidget {
  const _PublicTrip(this.api, this.id);
  final RoadMateApi api;
  final String id;

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Chi tiết chuyến đi')),
    body: _Remote<_Json>(
      () async => await api._request('GET', '/public/trips/$id'),
      (trip, _) => Column(
        children: [
          Expanded(
            child: ListView(
              children: [
                _TripPost(api, trip, detail: true),
                Padding(
                  padding: const EdgeInsets.fromLTRB(16, 10, 16, 8),
                  child: Text(
                    'Lộ trình',
                    style: Theme.of(context).textTheme.titleLarge,
                  ),
                ),
                if (_photos(trip).isNotEmpty && trip['plannedPolyline'] != null)
                  _RoutePreview(trip['plannedPolyline']),
                for (final point in [
                  trip['origin'],
                  ..._rows(trip['waypoints']),
                  trip['destination'],
                ])
                  ListTile(
                    dense: true,
                    leading: Icon(
                      point == trip['destination']
                          ? Icons.flag_outlined
                          : Icons.trip_origin,
                    ),
                    title: Text(point['name']),
                  ),
                ListTile(
                  leading: const Icon(Icons.collections_outlined),
                  title: const Text('Kỷ niệm'),
                  trailing: const Icon(Icons.chevron_right),
                  onTap: () => _open(
                    context,
                    _MemoryList(api, '/public/trips/$id/memories'),
                  ),
                ),
              ],
            ),
          ),
          SafeArea(
            top: false,
            minimum: const EdgeInsets.fromLTRB(16, 8, 16, 12),
            child: SizedBox(
              width: double.infinity,
              child: FilledButton.icon(
                onPressed: () => _cloneRoute(context, api, trip),
                icon: const Icon(Icons.add_road),
                label: const Text('Sao chép thành chuyến nháp'),
              ),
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
      final stats = person['stats'] as _Json? ?? {};
      return _PagedList(
        api,
        '/users/$id/trips',
        (t, _) => _TripPost(api, t),
        automatic: true,
        empty: 'Chưa có chuyến đi công khai.',
        header: (trips) {
          final cover = trips
              .where((t) => t['coverMediaUrl'] != null)
              .firstOrNull;
          return Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Card(
                clipBehavior: Clip.antiAlias,
                child: Column(
                  children: [
                    SizedBox(
                      height: 122,
                      child: Stack(
                        fit: StackFit.expand,
                        children: [
                          if (cover == null)
                            const _Landscape(scene: _Scene.forest)
                          else
                            _TripCover(cover),
                          const DecoratedBox(
                            decoration: BoxDecoration(
                              gradient: LinearGradient(
                                colors: [
                                  Color(0xe006322d),
                                  Color(0x9906322d),
                                  Colors.transparent,
                                ],
                              ),
                            ),
                          ),
                          Center(
                            child: ListTile(
                              leading: GestureDetector(
                                onTap: person['avatarUrl'] == null
                                    ? null
                                    : () => _viewAvatar(
                                        context,
                                        person['avatarUrl'],
                                      ),
                                child: CircleAvatar(
                                  radius: 22,
                                  backgroundColor: Colors.white,
                                  child: _avatar(person),
                                ),
                              ),
                              title: Text(
                                person['name'],
                                maxLines: 2,
                                overflow: TextOverflow.ellipsis,
                                style: Theme.of(context).textTheme.titleLarge
                                    ?.copyWith(color: Colors.white),
                              ),
                              subtitle: person['vehicleType'] == null
                                  ? null
                                  : Text(
                                      person['vehicleType'],
                                      maxLines: 1,
                                      overflow: TextOverflow.ellipsis,
                                      style: const TextStyle(
                                        color: Colors.white,
                                      ),
                                    ),
                            ),
                          ),
                        ],
                      ),
                    ),
                    const SizedBox(height: 16),
                    _RiderStats(stats),
                    Padding(
                      padding: const EdgeInsets.all(12),
                      child: Text(
                        '${stats['totalClonesReceived'] ?? 0} lượt sao chép cung đường',
                        textAlign: TextAlign.center,
                        style: Theme.of(context).textTheme.bodySmall,
                      ),
                    ),
                  ],
                ),
              ),
              const SectionLabel('Hành trình công khai'),
            ],
          );
        },
      );
    }),
  );
}
