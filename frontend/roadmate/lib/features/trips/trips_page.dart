part of '../../main.dart';

class TripsPage extends StatefulWidget {
  const TripsPage({
    required this.api,
    required this.runtime,
    this.refresh,
    super.key,
  });
  final RoadMateApi api;
  final TripRuntime runtime;
  final ValueListenable<int>? refresh;

  @override
  State<TripsPage> createState() => _TripsPageState();
}

class _TripsPageState extends State<TripsPage> with RefreshableTab<TripsPage> {
  @override
  ValueListenable<int>? get refreshSignal => widget.refresh;

  int version = 0;
  @override
  void reload() {
    if (mounted) setState(() => version++);
  }

  @override
  Widget build(BuildContext context) => Column(
    children: [
      Padding(
        padding: const EdgeInsets.fromLTRB(20, 16, 20, 4),
        child: Row(
          children: [
            Expanded(
              child: Text(
                'Chuyến đi của bạn',
                style: Theme.of(context).textTheme.headlineSmall,
              ),
            ),
            IconButton.filledTonal(
              tooltip: 'Theo dõi chuyến được chia sẻ',
              onPressed: () => Navigator.push<void>(
                context,
                MaterialPageRoute(
                  builder: (_) => SharedTripPage(api: widget.api),
                ),
              ),
              icon: const Icon(Icons.location_searching),
            ),
            const SizedBox(width: 8),
            IconButton.filled(
              tooltip: 'Lập chuyến mới',
              onPressed: () async {
                await Navigator.push<String>(
                  context,
                  MaterialPageRoute(
                    builder: (_) => TripPlannerPage(
                      api: widget.api,
                      runtime: widget.runtime,
                    ),
                  ),
                );
                reload();
              },
              icon: const Icon(Icons.add),
            ),
          ],
        ),
      ),
      Expanded(
        child: _PagedList(
          widget.api,
          '/trips/paged',
          (trip, refresh) => TripCard(
            key: ValueKey(trip['id']),
            api: widget.api,
            runtime: widget.runtime,
            trip: trip,
            onChanged: refresh,
          ),
          key: ValueKey(version),
          include: (trip) => trip['status'] != 'finished',
          empty:
              'Nhấn + để lập chuyến mới. Xem các chuyến đã đi trong Nhật ký.',
        ),
      ),
    ],
  );
}

class TripCard extends StatefulWidget {
  const TripCard({
    required this.api,
    required this.runtime,
    required this.trip,
    required this.onChanged,
    super.key,
  });
  final RoadMateApi api;
  final TripRuntime runtime;
  final Map<String, dynamic> trip;
  final VoidCallback onChanged;

  @override
  State<TripCard> createState() => _TripCardState();
}

class _TripCardState extends State<TripCard> {
  bool loading = false;

  String get id => widget.trip['id'] as String;
  String get status => widget.trip['status'] as String? ?? 'draft';

  static String statusLabel(String status) => switch (status) {
    'active' => 'Đang đi',
    'finished' => 'Đã kết thúc',
    _ => 'Bản nháp',
  };

  Future<void> _run(Future<void> Function() action) async {
    setState(() => loading = true);
    try {
      await action();
      widget.onChanged();
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context)
            .showSnackBar(SnackBar(content: Text('$e')));
      }
    } finally {
      if (mounted) setState(() => loading = false);
    }
  }

  Future<void> _start() => _run(() async {
    if (widget.runtime.isTracking && widget.runtime.activeTripId != id) {
      throw Exception('Hãy kết thúc chuyến đang chạy trước.');
    }
    await startTripAndNavigate(context, widget.api, widget.runtime, id);
  });

  Future<void> _resume() async {
    // Active on the server but not tracked here (e.g. app reinstalled).
    if (widget.runtime.activeTripId != id) {
      if (!await confirmMotorcycleMount(context) || !mounted) return;
      await _run(() => widget.runtime.startTracking(id));
    }
    if (mounted &&
        widget.runtime.activeTripId == id &&
        widget.runtime.isTracking) {
      await Navigator.of(context)
          .push(NavigationPage.route(widget.api, widget.runtime));
    }
  }

  Future<void> _edit() async {
    final full = await widget.api.getTrip(id);
    if (!mounted) return;
    await Navigator.push<String>(
      context,
      MaterialPageRoute(
        builder: (_) => TripPlannerPage(
          api: widget.api,
          runtime: widget.runtime,
          trip: full,
        ),
      ),
    );
    widget.onChanged();
  }

  Future<void> _delete() => _run(() async {
    final confirm = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Xoá chuyến nháp?'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Huỷ'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Xoá'),
          ),
        ],
      ),
    );
    if (confirm == true) await widget.api.deleteTrip(id);
  });

  void _summary() => Navigator.push(
    context,
    MaterialPageRoute(
      builder: (_) => TripSummaryPage(api: widget.api, tripId: id),
    ),
  );

  @override
  Widget build(BuildContext context) {
    final active = status == 'active';
    final start = parseTime(widget.trip['startTime']);
    return _TripPanel(
      trip: widget.trip,
      busy: loading,
      startLabel: active
          ? 'Mở dẫn đường'
          : status == 'finished'
          ? 'Tổng kết'
          : 'Bắt đầu',
      onStart: active
          ? _resume
          : status == 'finished'
          ? _summary
          : _start,
      onWeather: status == 'finished'
          ? null
          : () => _open(context, TripWeatherPage(api: widget.api, tripId: id)),
      onEdit: status == 'draft' ? _edit : null,
      onDelete: status == 'draft' ? _delete : null,
      onInventory: () =>
          _open(context, InventoryPage(api: widget.api, tripId: id)),
      onHistory: active
          ? () => _open(context, _AlertHistory(widget.api, id))
          : null,
      statusLabel: statusLabel(status),
      date: start == null ? null : formatDate(start),
    );
  }
}

/// The same controls stay in the same position on Home and Trips.
class _TripPanel extends StatelessWidget {
  const _TripPanel({
    required this.trip,
    required this.onStart,
    required this.onInventory,
    this.onWeather,
    this.onHistory,
    this.onEdit,
    this.onDelete,
    this.statusLabel = 'Bản nháp',
    this.startLabel = 'Bắt đầu',
    this.date,
    this.busy = false,
  });
  final _Json trip;
  final bool busy;
  final String statusLabel, startLabel;
  final String? date;
  final VoidCallback onInventory;
  final VoidCallback? onStart;
  final VoidCallback? onEdit, onWeather, onHistory, onDelete;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final draft = trip['status'] == 'draft';
    final tint = draft ? RoadMateColors.warningText(context) : scheme.primary;
    return Card(
      clipBehavior: Clip.antiAlias,
      child: Padding(
        padding: const EdgeInsets.fromLTRB(16, 14, 12, 12),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 10,
                    vertical: 5,
                  ),
                  decoration: BoxDecoration(
                    color: tint.withValues(alpha: .1),
                    borderRadius: BorderRadius.circular(20),
                  ),
                  child: Text(
                    statusLabel,
                    style: TextStyle(
                      fontSize: 12,
                      fontWeight: FontWeight.w700,
                      color: tint,
                    ),
                  ),
                ),
                const SizedBox(width: 8),
                Expanded(
                  child: Text(
                    _joined([date, formatKm(asDouble(trip['distanceKm']))]),
                    style: TextStyle(
                      color: scheme.onSurfaceVariant,
                      fontWeight: FontWeight.w600,
                      fontSize: 13,
                    ),
                  ),
                ),
                if (onEdit != null || onDelete != null)
                  PopupMenuButton<String>(
                    tooltip: 'Tuỳ chọn chuyến đi',
                    enabled: !busy,
                    icon: const Icon(Icons.more_horiz),
                    constraints: const BoxConstraints(minWidth: 162),
                    onSelected: (v) {
                      if (v == 'edit') {
                        onEdit?.call();
                      } else {
                        onDelete?.call();
                      }
                    },
                    itemBuilder: (_) => [
                      if (onEdit != null)
                        const PopupMenuItem(
                          value: 'edit',
                          child: Row(
                            children: [
                              Icon(Icons.edit_outlined, size: 20),
                              SizedBox(width: 10),
                              Text('Sửa chuyến'),
                            ],
                          ),
                        ),
                      if (onDelete != null)
                        PopupMenuItem(
                          value: 'delete',
                          child: Row(
                            children: [
                              Icon(
                                Icons.delete_outline,
                                size: 20,
                                color: scheme.error,
                              ),
                              const SizedBox(width: 10),
                              Text(
                                'Xoá',
                                style: TextStyle(color: scheme.error),
                              ),
                            ],
                          ),
                        ),
                    ],
                  ),
              ],
            ),
            Text(
              trip['title'] ?? 'Chuyến đi',
              style: Theme.of(context).textTheme.titleLarge,
            ),
            const SizedBox(height: 12),
            _Endpoints(trip['originName'], trip['destName']),
            const SizedBox(height: 12),
            const Divider(height: 1),
            const SizedBox(height: 10),
            Row(
              children: [
                Expanded(
                  child: FilledButton.icon(
                    onPressed: busy ? null : onStart,
                    icon: busy
                        ? SizedBox.square(
                            dimension: 17,
                            child: CircularProgressIndicator(
                              strokeWidth: 2,
                              color: scheme.primary,
                            ),
                          )
                        : Icon(
                            draft
                                ? Icons.near_me_rounded
                                : Icons.navigation_rounded,
                            size: 19,
                          ),
                    label: Text(
                      busy ? 'Đang xử lý…' : startLabel,
                      textAlign: TextAlign.center,
                    ),
                    style: FilledButton.styleFrom(
                      padding: const EdgeInsets.symmetric(horizontal: 10),
                    ),
                  ),
                ),
                const SizedBox(width: 8),
                if (MediaQuery.sizeOf(context).width >= 350 && draft)
                  TextButton.icon(
                    onPressed: onInventory,
                    icon: const Icon(Icons.backpack_outlined, size: 20),
                    label: const Text('Hành lý'),
                  )
                else
                  IconButton(
                    tooltip: 'Hành lý',
                    onPressed: onInventory,
                    icon: const Icon(Icons.backpack_outlined),
                  ),
                if (onHistory != null)
                  IconButton(
                    tooltip: 'Cảnh báo',
                    icon: const Icon(Icons.history),
                    onPressed: onHistory,
                  ),
                if (onWeather != null)
                  IconButton(
                    tooltip: 'Thời tiết trên tuyến',
                    icon: const Icon(Icons.cloud_outlined),
                    onPressed: onWeather,
                  ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}

class _Endpoints extends StatelessWidget {
  const _Endpoints(this.from, this.to);
  final String? from, to;
  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    return Row(
      children: [
        Column(
          children: [
            Icon(Icons.radio_button_checked, size: 15, color: scheme.primary),
            Container(height: 10, width: 1.5, color: scheme.outlineVariant),
            Icon(
              Icons.location_on_rounded,
              size: 17,
              color: scheme.brightness == Brightness.dark
                  ? RoadMateColors.amber
                  : const Color(0xffcc5c2c),
            ),
          ],
        ),
        const SizedBox(width: 10),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              for (final place in [from, to])
                Padding(
                  padding: const EdgeInsets.symmetric(vertical: 2),
                  child: Text(
                    place ?? '—',
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyle(
                      fontSize: 14,
                      color: scheme.onSurfaceVariant,
                    ),
                  ),
                ),
            ],
          ),
        ),
      ],
    );
  }
}
