part of '../../main.dart';

const _pace = {'chill': 'Thong thả', 'moderate': 'Vừa phải', 'fast': 'Nhanh'};

class CommunityPage extends StatelessWidget {
  const CommunityPage({
    required this.api,
    this.runtime,
    this.groups = false,
    this.saved = false,
    super.key,
  });
  final RoadMateApi api;
  final TripRuntime? runtime;
  final bool groups, saved;
  @override
  Widget build(BuildContext context) {
    final scrollTabs =
        MediaQuery.textScalerOf(context).scale(14) * 21 >
        MediaQuery.sizeOf(context).width;
    return DefaultTabController(
      length: 3,
      initialIndex: saved
          ? 2
          : groups
          ? 1
          : 0,
      child: Scaffold(
        appBar: AppBar(
          backgroundColor: Theme.of(context).scaffoldBackgroundColor,
          foregroundColor: Theme.of(context).colorScheme.onSurface,
          titleTextStyle: Theme.of(context).textTheme.headlineSmall
              ?.copyWith(fontWeight: FontWeight.w800),
          title: const Text('Cộng đồng'),
          actions: [
            IconButton(
              tooltip: 'Yêu cầu của tôi',
              onPressed: () => _open(context, _Requests(api)),
              icon: const Icon(Icons.mark_email_unread_outlined),
            ),
          ],
          bottom: TabBar(
            isScrollable: scrollTabs,
            tabAlignment: scrollTabs ? TabAlignment.start : TabAlignment.fill,
            labelColor: Theme.of(context).colorScheme.primary,
            unselectedLabelColor: Theme.of(context)
                .colorScheme
                .onSurfaceVariant,
            labelStyle: const TextStyle(
              fontSize: 14,
              fontWeight: FontWeight.w700,
            ),
            labelPadding: EdgeInsets.symmetric(horizontal: scrollTabs ? 14 : 4),
            indicatorSize: TabBarIndicatorSize.tab,
            indicatorPadding: const EdgeInsets.symmetric(horizontal: 12),
            dividerColor: Theme.of(context).colorScheme.outlineVariant,
            tabs: const [
              Tab(text: 'Cung đường'),
              Tab(text: 'Tìm đoàn'),
              Tab(text: 'Đã lưu'),
            ],
          ),
        ),
        body: TabBarView(
          children: [
            _Discover(api, runtime, false),
            _Discover(api, runtime, true),
            _PagedList(
              api,
              '/me/bookmarks',
              (trip, refresh) => _TripPost(api, trip),
              automatic: true,
              empty: 'Lưu chuyến đi để xem lại tại đây.',
            ),
          ],
        ),
      ),
    );
  }
}

class _Discover extends StatefulWidget {
  const _Discover(this.api, this.runtime, this.groups);
  final RoadMateApi api;
  final TripRuntime? runtime;
  final bool groups;
  @override
  State<_Discover> createState() => _DiscoverState();
}

class _DiscoverState extends State<_Discover>
    with AutomaticKeepAliveClientMixin {
  @override
  bool get wantKeepAlive => true;

  bool locating = false;
  Future<void> _nearby() async {
    if (locating) return;
    if (filters['nearLat'] != null) {
      setState(() {
        filters = {...filters}
          ..remove('nearLat')
          ..remove('nearLng')
          ..remove('radiusKm');
      });
      return;
    }
    setState(() => locating = true);
    try {
      final pos = await currentPositionWithPermission();
      if (mounted) {
        setState(
          () => filters = {
            ...filters,
            'nearLat': pos.latitude.toStringAsFixed(3),
            'nearLng': pos.longitude.toStringAsFixed(3),
            if (widget.groups) 'radiusKm': 25,
          },
        );
      }
    } catch (e) {
      if (mounted) _notice(context, e);
    } finally {
      if (mounted) setState(() => locating = false);
    }
  }

  _Json filters = {};
  String query = '';
  Future<void> filter() async {
    final group = widget.groups;
    final draft = {...filters};
    String? dateLabel(String field) =>
        draft[field] == null ? null : formatDate(parseTime(draft[field])!);
    final ok = await _editor(
      context,
      'Bộ lọc',
      (update) => [
        _field('Thẻ', draft['tag'], (v) => draft['tag'] = v),
        if (group) ...[
          _choice('Tốc độ', draft['pace'] ?? '', {
            '': 'Tất cả',
            ..._pace,
          }, (v) => draft['pace'] = v),
          _field(
            'Dung tích tối thiểu (cc)',
            draft['minBikeCc'],
            (v) => draft['minBikeCc'] = v,
            number: true,
          ),
          _field(
            'Dung tích tối đa (cc)',
            draft['maxBikeCc'],
            (v) => draft['maxBikeCc'] = v,
            number: true,
          ),
          for (final key in ['departFrom', 'departTo'])
            OutlinedButton(
              onPressed: () async {
                final day = await showDatePicker(
                  context: context,
                  firstDate: DateTime(2020),
                  lastDate: DateTime(2100),
                );
                if (day != null && mounted) {
                  update(
                    () => draft[key] =
                        (key == 'departTo'
                                ? day
                                      .add(const Duration(days: 1))
                                      .subtract(const Duration(seconds: 1))
                                : day)
                            .toUtc()
                            .toIso8601String(),
                  );
                }
              },
              child: Text(
                '${key == 'departFrom' ? 'Từ ngày' : 'Đến ngày'} · ${dateLabel(key) ?? 'Chọn'}',
              ),
            ),
          OutlinedButton.icon(
            onPressed: () async {
              final place = await PlaceSearchPage.pick(
                context,
                widget.api,
                'Tìm đoàn gần',
              );
              if (place != null && mounted) {
                update(() {
                  draft['nearLat'] = place['lat'];
                  draft['nearLng'] = place['lng'];
                  draft['radiusKm'] ??= 25;
                });
              }
            },
            icon: const Icon(Icons.near_me_outlined),
            label: Text(
              draft['nearLat'] == null
                  ? 'Chọn vị trí'
                  : '${draft['nearLat']}, ${draft['nearLng']}',
            ),
          ),
          if (draft['nearLat'] != null)
            _field(
              'Bán kính (km)',
              draft['radiusKm'],
              (v) => draft['radiusKm'] = v,
              number: true,
            ),
          SwitchListTile(
            contentPadding: EdgeInsets.zero,
            title: const Text('Chỉ đoàn còn chỗ'),
            value: draft['hasSlotsOnly'] ?? true,
            onChanged: (v) => update(() => draft['hasSlotsOnly'] = v),
          ),
        ] else ...[
          _choice('Sắp xếp', draft['sort'] ?? 'recent', {
            'recent': 'Mới nhất',
            'popular': 'Phổ biến',
          }, (v) => draft['sort'] = v),
          _field(
            'Tối thiểu (km)',
            draft['minKm'],
            (v) => draft['minKm'] = v,
            number: true,
          ),
          _field(
            'Tối đa (km)',
            draft['maxKm'],
            (v) => draft['maxKm'] = v,
            number: true,
          ),
        ],
      ],
      () async {},
      action: 'Áp dụng',
    );
    if (ok && mounted) setState(() => filters = draft);
  }

  @override
  Widget build(BuildContext context) {
    super.build(context);
    return Column(
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 12, 8, 4),
          child: Row(
            children: [
              Expanded(
                child: TextField(
                  textInputAction: TextInputAction.search,
                  onSubmitted: (v) => setState(() => query = v),
                  onChanged: (v) {
                    if (v.isEmpty) setState(() => query = '');
                  },
                  decoration: InputDecoration(
                    isDense: true,
                    hintText: widget.groups
                        ? 'Tìm đoàn, điểm đến'
                        : 'Tìm cung đường',
                    prefixIcon: const Icon(Icons.search),
                  ),
                ),
              ),
              IconButton(
                tooltip: 'Bộ lọc',
                onPressed: filter,
                icon: const Icon(Icons.tune),
              ),
              if (filters.isNotEmpty)
                IconButton(
                  tooltip: 'Bỏ bộ lọc',
                  onPressed: () => setState(() => filters = {}),
                  icon: const Icon(Icons.filter_alt_off),
                ),
            ],
          ),
        ),
        SingleChildScrollView(
          scrollDirection: Axis.horizontal,
          padding: const EdgeInsets.symmetric(horizontal: 16),
          child: Row(
            spacing: 8,
            children: [
              if (!widget.groups)
                for (final e in const {
                  'recent': 'Mới nhất',
                  'popular': 'Phổ biến',
                }.entries)
                  ChoiceChip(
                    showCheckmark: false,
                    label: Text(e.value),
                    selected: (filters['sort'] ?? 'recent') == e.key,
                    onSelected: (_) =>
                        setState(() => filters = {...filters, 'sort': e.key}),
                  ),
              FilterChip(
                label: Text(
                  locating
                      ? 'Đang tìm…'
                      : filters['nearLat'] != null
                      ? "Trong ${filters['radiusKm'] ?? 25} km"
                      : 'Gần bạn',
                ),
                selected: filters['nearLat'] != null,
                avatar: const Icon(Icons.near_me_outlined, size: 16),
                onSelected: locating ? null : (_) => _nearby(),
              ),
              if (widget.groups)
                FilterChip(
                  label: const Text('Còn chỗ'),
                  selected: filters['hasSlotsOnly'] ?? true,
                  onSelected: (v) =>
                      setState(() => filters = {...filters, 'hasSlotsOnly': v}),
                ),
            ],
          ),
        ),
        Expanded(
          child: _PagedList(
            widget.api,
            widget.groups ? '/groups/public' : '/feed/trips',
            (item, refresh) => widget.groups
                ? _GroupPost(widget.api, item, widget.runtime, refresh)
                : _TripPost(widget.api, item),
            automatic: true,
            params: {
              'q': query,
              if (widget.groups) 'hasSlotsOnly': true,
              ...filters,
            },
            empty: 'Chưa có kết quả phù hợp.',
          ),
        ),
      ],
    );
  }
}

Widget _cover(String? url) => url == null
    ? const SizedBox.shrink()
    : AspectRatio(
        aspectRatio: 2.3,
        child: Image.network(
          url,
          fit: BoxFit.cover,
          errorBuilder: (_, _, _) =>
              const Center(child: Icon(Icons.landscape_outlined)),
        ),
      );
Widget _avatar(_Json person) {
  final name = person['name'] as String? ?? '';
  return person['avatarUrl'] == null
      ? InitialAvatar(name, radius: 19)
      : CircleAvatar(
          radius: 19,
          foregroundImage: NetworkImage(person['avatarUrl']),
          onForegroundImageError: (_, _) {},
          child: const Icon(Icons.person_outline),
        );
}

Widget _rider(
  BuildContext context,
  RoadMateApi api,
  _Json owner, {
  String? time,
}) => ListTile(
  leading: _avatar(owner),
  title: Text(owner['name']),
  subtitle: Text(
    _joined([owner['vehicleType'], time]),
    maxLines: 1,
    overflow: TextOverflow.ellipsis,
  ),
  trailing: const Icon(Icons.chevron_right),
  onTap: () => _open(context, _RiderProfile(api, owner['id'])),
);
Widget _tagLine(_Json item) => Wrap(
  spacing: 10,
  children: [
    for (final tag in item['tags'] ?? [])
      Builder(
        builder: (context) => Padding(
          padding: const EdgeInsets.only(top: 6),
          child: Text(
            '#$tag',
            style: TextStyle(
              color: Theme.of(context).colorScheme.primary,
              fontWeight: FontWeight.w600,
            ),
          ),
        ),
      ),
  ],
);
String _distance(_Json trip) => _joined([
  formatKm(asDouble(trip['distanceKm'])),
  if (trip['etaMinutes'] != null) formatMinutes(trip['etaMinutes']),
]);
