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

  void _open(Map<String, dynamic> trip) => Navigator.push(
    context,
    MaterialPageRoute(
      builder: (_) => JournalDetailPage(
        api: widget.api,
        runtime: widget.runtime,
        tripId: trip['id'] as String,
      ),
    ),
  ).then((_) => reload());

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
            if (values.isNotEmpty) const SectionLabel('Chuyến đã đi'),
            for (final trip in values)
              _JournalTripCard(trip: trip, onTap: () => _open(trip)),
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
                      child: _Landscape(scene: _sceneFor(trip), compact: true),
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
