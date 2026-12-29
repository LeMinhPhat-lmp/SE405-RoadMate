part of '../../main.dart';

/// RM/06 – greeting, "Bạn muốn phượt đi đâu?", the running trip, upcoming
/// drafts and recent trips.
class HomePage extends StatefulWidget {
  const HomePage({
    required this.api,
    required this.runtime,
    required this.onTripCreated,
    this.onOpenTab,
    this.refresh,
    super.key,
  });
  final RoadMateApi api;
  final TripRuntime runtime;
  final ValueChanged<String> onTripCreated;
  final ValueChanged<int>? onOpenTab;
  final ValueListenable<int>? refresh;

  @override
  State<HomePage> createState() => _HomePageState();
}

class _HomePageState extends State<HomePage> with RefreshableTab<HomePage> {
  @override
  ValueListenable<int>? get refreshSignal => widget.refresh;

  late Future<(Map<String, dynamic>?, List<Map<String, dynamic>>)> data =
      _load();
  String? startingId;
  late Future<List<_Json>> popular = _popular();
  late Future<List<_Json>> groups = widget.api.getGroups();

  Future<List<_Json>> _popular() async {
    final data = await widget.api._request(
      'GET',
      '/feed/trips?sort=popular&limit=6',
    );
    return _rows(data['items']);
  }

  Future<void> _library(bool journal) async {
    await _open(context, _Library(widget.api, widget.runtime, journal));
    if (mounted) reload();
  }

  Future<(Map<String, dynamic>?, List<Map<String, dynamic>>)> _load() async {
    final trips = await widget.api.getTrips();
    Map<String, dynamic>? me;
    try {
      me = await widget.api.getMe();
    } on Object {
      // Greeting falls back to a generic name.
    }
    return (me, trips);
  }

  @override
  void reload() => setState(() {
    data = _load();
    if (widget.onOpenTab != null) {
      popular = _popular();
      groups = widget.api.getGroups();
    }
  });

  static String _greeting() {
    final hour = DateTime.now().hour;
    if (hour < 11) return 'Chào buổi sáng';
    if (hour < 14) return 'Chào buổi trưa';
    if (hour < 18) return 'Chào buổi chiều';
    return 'Chào buổi tối';
  }

  Future<void> _plan([Map<String, dynamic>? trip]) async {
    Map<String, dynamic>? full;
    if (trip != null) {
      try {
        full = await widget.api.getTrip(trip['id'] as String);
      } on Object catch (exception) {
        if (mounted) {
          ScaffoldMessenger.of(context)
              .showSnackBar(SnackBar(content: Text('$exception')));
        }
        return;
      }
    }
    if (!mounted) return;
    final id = await Navigator.push<String>(
      context,
      MaterialPageRoute(
        builder: (_) => TripPlannerPage(
          api: widget.api,
          runtime: widget.runtime,
          trip: full,
        ),
      ),
    );
    if (!mounted) return;
    if (id != null) widget.onTripCreated(id);
    reload();
  }

  Future<void> _start(Map<String, dynamic> trip) async {
    if (widget.runtime.isTracking) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Hãy kết thúc chuyến đang chạy trước.')),
      );
      return;
    }
    setState(() => startingId = trip['id'] as String);
    try {
      final started = await startTripAndNavigate(
        context,
        widget.api,
        widget.runtime,
        trip['id'] as String,
      );
      if (started && mounted) widget.onTripCreated(trip['id'] as String);
    } on Object catch (exception) {
      if (mounted) {
        ScaffoldMessenger.of(context)
            .showSnackBar(SnackBar(content: Text('$exception')));
      }
    } finally {
      if (mounted) {
        setState(() => startingId = null);
        reload();
      }
    }
  }

  @override
  Widget build(BuildContext context) => RefreshIndicator(
    onRefresh: () async => reload(),
    child: FutureBuilder<(Map<String, dynamic>?, List<Map<String, dynamic>>)>(
      future: data,
      builder: (context, snapshot) {
        final me = snapshot.data?.$1;
        final trips = snapshot.data?.$2 ?? const <Map<String, dynamic>>[];
        final drafts = trips
            .where((trip) => trip['status'] == 'draft')
            .toList();
        final recent = trips
            .where((trip) => trip['status'] == 'finished')
            .toList();
        final theme = Theme.of(context);
        final scheme = theme.colorScheme;
        return ListView(
          padding: const EdgeInsets.fromLTRB(18, 18, 18, 28),
          children: [
            Row(
              children: [
                IconButton(
                  padding: EdgeInsets.zero,
                  tooltip: 'Hồ sơ của tôi',
                  onPressed: () => widget.onOpenTab?.call(4),
                  icon: me?['avatarUrl'] == null
                      ? InitialAvatar(me?['name'], radius: 23)
                      : _avatar(me!),
                ),
                const SizedBox(width: 10),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(_greeting(), style: theme.textTheme.bodySmall),
                      Text(
                        me?['name'] ?? 'RoadMate',
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        style: theme.textTheme.titleLarge,
                      ),
                    ],
                  ),
                ),
                const SizedBox(width: 8),
                FilledButton.icon(
                  onPressed: () =>
                      Navigator.of(context).push(SosPage.route(widget.runtime)),
                  style: FilledButton.styleFrom(
                    backgroundColor: scheme.errorContainer,
                    foregroundColor: scheme.onErrorContainer,
                    shape: const StadiumBorder(),
                    minimumSize: const Size(0, 44),
                    padding: const EdgeInsets.symmetric(horizontal: 14),
                  ),
                  icon: const Icon(Icons.emergency_rounded, size: 18),
                  label: const Text('SOS'),
                ),
              ],
            ),
            const SizedBox(height: 18),
            _JourneyBanner(
              onTap: () => _plan(),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    drafts.isEmpty
                        ? 'Bạn muốn\nđi đâu?'
                        : 'Sẵn sàng lên đường?',
                    style: TextStyle(
                      fontSize: drafts.isEmpty ? 29 : 21,
                      height: 1.12,
                      letterSpacing: -.5,
                      fontWeight: FontWeight.w800,
                      color: Colors.white,
                    ),
                  ),
                  const SizedBox(height: 14),
                  Container(
                    padding: const EdgeInsets.symmetric(
                      horizontal: 13,
                      vertical: 11,
                    ),
                    decoration: BoxDecoration(
                      color: const Color(0xffc6f5aa),
                      borderRadius: BorderRadius.circular(24),
                    ),
                    child: const Row(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        Flexible(
                          child: Text(
                            'Lập chuyến đi mới',
                            style: TextStyle(
                              color: Color(0xff073f36),
                              fontSize: 13,
                              fontWeight: FontWeight.w800,
                            ),
                          ),
                        ),
                        SizedBox(width: 8),
                        Icon(
                          Icons.arrow_forward_rounded,
                          size: 17,
                          color: Color(0xff073f36),
                        ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
            const SizedBox(height: 16),
            LayoutBuilder(
              builder: (context, constraints) {
                final shortcuts = [
                  _Shortcut(
                    'Tiện ích',
                    Icons.local_gas_station_outlined,
                    scheme.primary,
                    () => _open(
                      context,
                      UtilityPage(api: widget.api, runtime: widget.runtime),
                    ),
                  ),
                  _Shortcut(
                    'Thời tiết',
                    Icons.wb_sunny_outlined,
                    RoadMateColors.warningText(context),
                    () => _pointWeather(context, widget.api),
                  ),
                  _Shortcut(
                    'Theo dõi',
                    Icons.share_location,
                    theme.brightness == Brightness.dark
                        ? const Color(0xff81ceff)
                        : const Color(0xff2068a1),
                    () => _open(context, SharedTripPage(api: widget.api)),
                  ),
                  _Shortcut(
                    'RoadMate AI',
                    Icons.auto_awesome_rounded,
                    theme.brightness == Brightness.dark
                        ? const Color(0xffc5b1ff)
                        : const Color(0xff7250b4),
                    () => _open(
                      context,
                      AssistantPage(
                        api: widget.api,
                        tripId: widget.runtime.activeTripId,
                        tripTitle: widget.runtime.trip?['title'],
                      ),
                    ),
                  ),
                ];
                final wrap =
                    constraints.maxWidth <
                    MediaQuery.textScalerOf(context).scale(12) * 22;
                return Wrap(
                  runSpacing: 14,
                  children: [
                    for (final item in shortcuts)
                      SizedBox(
                        width: constraints.maxWidth / (wrap ? 2 : 4),
                        child: item,
                      ),
                  ],
                );
              },
            ),
            if (widget.runtime.isTracking) ...[
              const SectionLabel('Đang đi'),
              Card(
                child: ListTile(
                  leading: const _IconTile(Icons.navigation),
                  title: Text(widget.runtime.trip?['title'] ?? 'Chuyến đi'),
                  subtitle: Text(
                    'Đã đi ${formatDistance(widget.runtime.distanceMeters)}',
                  ),
                  trailing: const Icon(Icons.chevron_right),
                  onTap: () => Navigator.of(context)
                      .push(NavigationPage.route(widget.api, widget.runtime)),
                ),
              ),
            ],
            const SizedBox(height: 12),
            Row(
              children: [
                Expanded(
                  child: Text(
                    'Chuyến sắp tới',
                    style: theme.textTheme.titleLarge,
                  ),
                ),
                TextButton(
                  onPressed: () => _library(false),
                  child: const Text('Chuyến đi'),
                ),
              ],
            ),
            if (snapshot.connectionState == ConnectionState.waiting &&
                !snapshot.hasData)
              const LinearProgressIndicator()
            else if (snapshot.hasError)
              ErrorBanner(snapshot.error.toString())
            else if (drafts.isEmpty)
              const EmptyState(
                text: 'Chưa có chuyến nháp. Lập chuyến mới nhé!',
                icon: Icons.route_outlined,
              ),
            for (final trip in drafts.take(2))
              _TripPanel(
                trip: trip,
                busy: startingId == trip['id'],
                onStart: startingId == null ? () => _start(trip) : null,
                onEdit: () => _plan(trip),
                onInventory: () => _open(
                  context,
                  InventoryPage(api: widget.api, tripId: trip['id']),
                ),
                onWeather: () => _open(
                  context,
                  TripWeatherPage(api: widget.api, tripId: trip['id']),
                ),
              ),
            if (widget.onOpenTab != null) ...[
              _HomeGroups(
                groups,
                () => widget.onOpenTab!(3),
                key: ObjectKey(data),
              ),
              FutureBuilder<List<_Json>>(
                future: popular,
                builder: (context, snapshot) {
                  final routes = snapshot.data ?? [];
                  if (routes.isEmpty) return const SizedBox.shrink();
                  return Column(
                    children: [
                      Row(
                        children: [
                          Expanded(
                            child: Text(
                              'Cung đường nổi bật',
                              style: theme.textTheme.titleLarge,
                            ),
                          ),
                          TextButton(
                            onPressed: () => widget.onOpenTab!(1),
                            child: const Text('Khám phá'),
                          ),
                        ],
                      ),
                      SizedBox(
                        height: math.max(
                          174,
                          MediaQuery.textScalerOf(context).scale(140),
                        ),
                        child: ListView.separated(
                          scrollDirection: Axis.horizontal,
                          itemCount: routes.length,
                          separatorBuilder: (_, _) => const SizedBox(width: 12),
                          itemBuilder: (_, i) => SizedBox(
                            width: 230,
                            child: _AlbumTile(
                              routes[i],
                              () =>
                                  _open(
                                    context,
                                    _PublicTrip(widget.api, routes[i]['id']),
                                  ).then((_) {
                                    if (mounted) reload();
                                  }),
                            ),
                          ),
                        ),
                      ),
                    ],
                  );
                },
              ),
            ],
            if (recent.isNotEmpty) ...[
              const SizedBox(height: 10),
              Row(
                children: [
                  Expanded(
                    child: Text(
                      'Chuyến gần đây',
                      style: theme.textTheme.titleLarge,
                    ),
                  ),
                  TextButton(
                    onPressed: () => _library(true),
                    child: const Text('Nhật ký'),
                  ),
                ],
              ),
              for (final trip in recent.take(2))
                _JournalTripCard(
                  trip: trip,
                  onTap: () => _open(
                    context,
                    JournalDetailPage(api: widget.api, tripId: trip['id']),
                  ),
                ),
            ],
          ],
        );
      },
    ),
  );
}

class _Shortcut extends StatelessWidget {
  const _Shortcut(this.title, this.icon, this.tint, this.onTap);
  final String title;
  final IconData icon;
  final Color tint;
  final VoidCallback onTap;
  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(horizontal: 3),
    child: Semantics(
      button: true,
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(16),
        child: Column(
          children: [
            _IconTile(icon, color: tint, size: 50),
            const SizedBox(height: 7),
            Text(
              title,
              textAlign: TextAlign.center,
              style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w600),
            ),
          ],
        ),
      ),
    ),
  );
}

class _HomeGroups extends StatelessWidget {
  const _HomeGroups(this.groups, this.open, {super.key});
  final Future<List<_Json>> groups;
  final VoidCallback open;

  @override
  Widget build(BuildContext context) => FutureBuilder<List<_Json>>(
    future: groups,
    builder: (context, snapshot) {
      final active =
          snapshot.data?.where((g) => g['status'] != 'closed').toList() ?? [];
      if (active.isEmpty) return const SizedBox.shrink();
      return Card(
        child: ListTile(
          onTap: open,
          leading: const _IconTile(Icons.groups_rounded),
          title: Text(
            active.first['name'] ?? 'Nhóm',
            maxLines: 1,
            overflow: TextOverflow.ellipsis,
          ),
          subtitle: Text(
            _joined([
              _departure(active.first),
              if (active.length > 1) '+${active.length - 1} nhóm',
            ]),
          ),
          trailing: const Icon(Icons.chevron_right),
        ),
      );
    },
  );
}
