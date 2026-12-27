part of '../../main.dart';

/// RM/18 – journal list: totals, the trip being recorded (quick note/photo)
/// and past trips. Opening a trip shows its timeline and photo map.
class JournalPage extends StatefulWidget {
  const JournalPage({
    required this.api,
    required this.tripId,
    this.runtime,
    this.refresh,
    super.key,
  });
  final RoadMateApi api;
  final TripRuntime? runtime;
  final ValueListenable<int>? refresh;

  /// Trip currently recorded (or just created).
  final String? tripId;

  @override
  State<JournalPage> createState() => _JournalPageState();
}

class _JournalPageState extends State<JournalPage>
    with RefreshableTab<JournalPage> {
  @override
  ValueListenable<int>? get refreshSignal => widget.refresh;

  late Future<List<Map<String, dynamic>>> trips;
  bool grid = true;

  @override
  void initState() {
    super.initState();
    trips = _load();
  }

  @override
  void didUpdateWidget(covariant JournalPage oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.tripId != widget.tripId) {
      setState(() {
        trips = _load();
      });
    }
  }

  Future<List<Map<String, dynamic>>> _load() async {
    final all = await widget.api.getTrips();
    return all.where((trip) => trip['status'] == 'finished').toList();
  }

  @override
  void reload() => setState(() {
    trips = _load();
  });

  void _open(Map<String, dynamic> trip) =>
      Navigator.push(
        context,
        MaterialPageRoute(
          builder: (_) => JournalDetailPage(
            api: widget.api,
            runtime: widget.runtime,
            tripId: trip['id'] as String,
          ),
        ),
      ).then((_) {
        if (mounted) reload();
      });

  @override
  Widget build(BuildContext context) => RefreshIndicator(
    onRefresh: () async => reload(),
    child: FutureBuilder<List<Map<String, dynamic>>>(
      future: trips,
      builder: (context, snapshot) {
        final values = snapshot.data ?? [];
        final totalKm = values.fold<double>(
          0,
          (sum, trip) => sum + (asDouble(trip['distanceKm']) ?? 0),
        );
        return ListView(
          padding: const EdgeInsets.all(20),
          children: [
            const Text(
              'Nhật ký',
              style: TextStyle(fontSize: 28, fontWeight: FontWeight.w800),
            ),
            const SizedBox(height: 12),
            _JourneyBanner(
              scene: _Scene.coast,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    formatKm(totalKm),
                    style: const TextStyle(
                      fontSize: 27,
                      color: Colors.white,
                      fontWeight: FontWeight.w800,
                    ),
                  ),
                  Text(
                    'Đã đi ${values.length} chuyến',
                    style: const TextStyle(
                      color: Colors.white,
                      fontWeight: FontWeight.w500,
                    ),
                  ),
                ],
              ),
            ),
            if (snapshot.connectionState == ConnectionState.waiting)
              const Padding(
                padding: EdgeInsets.all(24),
                child: Center(child: CircularProgressIndicator()),
              )
            else if (snapshot.hasError)
              ErrorBanner(snapshot.error.toString())
            else if (values.isEmpty)
              const EmptyState(
                text: 'Sau khi kết thúc chuyến đi, bạn có thể xem lại hành trình tại đây.',
              ),
            if (widget.runtime?.activeTripId != null)
              Card(
                child: ListTile(
                  leading: const _IconTile(Icons.edit_note),
                  title: const Text('Nhật ký chuyến đang đi'),
                  trailing: const Icon(Icons.chevron_right),
                  onTap: () => _open({'id': widget.runtime!.activeTripId}),
                ),
              ),
            if (values.isNotEmpty) ...[
              Row(
                children: [
                  const Expanded(child: SectionLabel('Chuyến đã đi')),
                  IconButton(
                    tooltip: grid ? 'Dạng danh sách' : 'Dạng album',
                    onPressed: () => setState(() => grid = !grid),
                    icon: Icon(
                      grid ? Icons.view_list_outlined : Icons.grid_view_rounded,
                    ),
                  ),
                ],
              ),
              if (grid)
                _AlbumGrid(values, _open)
              else
                for (final trip in values)
                  _JournalTripCard(trip: trip, onTap: () => _open(trip)),
            ],
          ],
        );
      },
    ),
  );
}

class _JournalTripCard extends StatelessWidget {
  const _JournalTripCard({required this.trip, required this.onTap});
  final Map<String, dynamic> trip;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final start = parseTime(trip['startTime']);
    final end = parseTime(trip['endTime']);
    final days = start == null || end == null
        ? 1
        : end.toLocal().difference(start.toLocal()).inDays + 1;
    return Card(
      child: InkWell(
        borderRadius: BorderRadius.circular(18),
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(12),
          child: Column(
            children: [
              Row(
                children: [
                  ClipRRect(
                    borderRadius: BorderRadius.circular(13),
                    child: SizedBox(
                      width: 64,
                      height: 74,
                      child: _TripCover(trip),
                    ),
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          trip['title'] as String? ?? 'Chuyến đi',
                          style: const TextStyle(
                            fontWeight: FontWeight.w800,
                            fontSize: 16,
                          ),
                        ),
                        Text(
                          start == null
                              ? 'Chưa bắt đầu'
                              : '${formatDate(start)} · $days ngày',
                          style: TextStyle(
                            color: Theme.of(context)
                                .colorScheme
                                .onSurfaceVariant,
                          ),
                        ),
                        Text(
                          '${formatKm(asDouble(trip['distanceKm']))} · ${trip['originName']} – ${trip['destName']}',
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                          style: TextStyle(
                            color: Theme.of(context)
                                .colorScheme
                                .onSurfaceVariant,
                          ),
                        ),
                      ],
                    ),
                  ),
                  const Icon(Icons.chevron_right),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _Library extends StatelessWidget {
  const _Library(this.api, this.runtime, this.journal);
  final RoadMateApi api;
  final TripRuntime runtime;
  final bool journal;
  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Hành trình của tôi')),
    body: SafeArea(
      child: Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 800),
          child: journal
              ? JournalPage(
                  api: api,
                  runtime: runtime,
                  tripId: runtime.activeTripId,
                )
              : TripsPage(api: api, runtime: runtime),
        ),
      ),
    ),
  );
}

class _AlbumGrid extends StatelessWidget {
  const _AlbumGrid(this.trips, this.open);
  final List<_Json> trips;
  final ValueChanged<_Json> open;

  @override
  Widget build(BuildContext context) => LayoutBuilder(
    builder: (context, box) {
      final scale = MediaQuery.textScalerOf(context).scale(14) / 14;
      final count = box.maxWidth > 560
          ? 3
          : scale > 1.25 || box.maxWidth < 265
          ? 1
          : 2;
      final width = (box.maxWidth - (count - 1) * 10) / count;
      return Wrap(
        spacing: 10,
        runSpacing: 10,
        children: [
          for (final trip in trips)
            SizedBox(
              width: width,
              height: math.max(170 * scale, width * .94),
              child: _AlbumTile(trip, () => open(trip)),
            ),
        ],
      );
    },
  );
}

class _AlbumTile extends StatelessWidget {
  const _AlbumTile(this.trip, this.open);
  final _Json trip;
  final VoidCallback open;
  @override
  Widget build(BuildContext context) {
    final when = parseTime(trip['startTime']);
    return ClipRRect(
      borderRadius: BorderRadius.circular(18),
      child: Stack(
        fit: StackFit.expand,
        children: [
          _TripCover(trip),
          const DecoratedBox(
            decoration: BoxDecoration(
              gradient: LinearGradient(
                begin: Alignment.topCenter,
                end: Alignment.bottomCenter,
                colors: [
                  Colors.transparent,
                  Color(0x33001110),
                  Color(0xf5001715),
                ],
                stops: [0, .27, 1],
              ),
            ),
          ),
          Padding(
            padding: const EdgeInsets.all(12),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              mainAxisAlignment: MainAxisAlignment.end,
              children: [
                if (trip['visibility'] != null)
                  Align(
                    alignment: Alignment.topRight,
                    child: CircleAvatar(
                      radius: 14,
                      backgroundColor: Colors.black54,
                      child: Icon(
                        trip['visibility'] == 'public'
                            ? Icons.public
                            : Icons.lock_outline,
                        color: Colors.white,
                        size: 16,
                      ),
                    ),
                  ),
                const Spacer(),
                Text(
                  trip['title'] ?? 'Chuyến đi',
                  maxLines: 2,
                  overflow: TextOverflow.ellipsis,
                  style: const TextStyle(
                    color: Colors.white,
                    fontSize: 17,
                    fontWeight: FontWeight.w800,
                    height: 1.18,
                  ),
                ),
                const SizedBox(height: 6),
                Text(
                  formatKm(asDouble(trip['distanceKm'])),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: const TextStyle(
                    color: Color(0xffc6f5aa),
                    fontWeight: FontWeight.bold,
                  ),
                ),
                if (when != null)
                  Text(
                    formatDate(when),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: const TextStyle(fontSize: 12, color: Colors.white),
                  ),
              ],
            ),
          ),
          Material(
            color: Colors.transparent,
            child: InkWell(onTap: open),
          ),
        ],
      ),
    );
  }
}
