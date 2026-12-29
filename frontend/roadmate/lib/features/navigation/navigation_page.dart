part of '../../main.dart';

Future<bool> confirmMotorcycleMount(BuildContext context) async =>
    await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        scrollable: true,
        icon: const Icon(Icons.two_wheeler),
        title: const Text('Gắn trên giá đỡ xe máy'),
        content: const Text(
          'Cố định điện thoại trên xe, dựng xe thẳng và giữ yên vài giây trước khi đi. Không để máy trong túi hoặc cầm tay. Khi tháo máy, hãy bật chế độ nghỉ trước.\n\nPhát hiện va chạm có thể bỏ sót hoặc báo nhầm. Hãy dùng SOS khi cần.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Quay lại'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Đã gắn chắc chắn'),
          ),
        ],
      ),
    ) ??
    false;

/// Starts [tripId] on the server, begins GPS + safety monitoring and opens
/// navigation (doc flow 1). Returns false when the trip could not start.
Future<bool> startTripAndNavigate(
  BuildContext context,
  RoadMateApi api,
  TripRuntime runtime,
  String tripId, {
  DateTime? expectedReturnTime,
  List<String>? alertContactIds,
  bool? liveShare,
  String? shareWithGroupId,
  bool notifyGroup = false,
  bool mountConfirmed = false,
}) async {
  if (!mountConfirmed && !await confirmMotorcycleMount(context)) return false;
  if (!context.mounted) return false;
  final messenger = ScaffoldMessenger.of(context);
  final navigator = Navigator.of(context);
  final result = await api.startTrip(
    tripId,
    expectedReturnTime: expectedReturnTime,
    alertContactIds: alertContactIds,
    liveShare: liveShare,
  );
  final trip = Map<String, dynamic>.from(result['trip'] as Map);
  // Attach only an active trip. A failed link must not strand a running
  // trip without navigation or safety monitoring.
  if (shareWithGroupId != null) {
    try {
      await api.attachTripToGroup(tripId, shareWithGroupId);
      trip['groupId'] = shareWithGroupId;
      if (notifyGroup) {
        final prefs = await SharedPreferences.getInstance();
        await prefs.setString('crash_group_$tripId', shareWithGroupId);
      }
    } on Object {
      messenger.showSnackBar(
        const SnackBar(
          content: Text(
            'Chưa xác nhận được chia sẻ vị trí. Kiểm tra lại trong Thêm → Đi nhóm.',
          ),
        ),
      );
    }
  }
  try {
    await runtime.startTracking(tripId, tripData: trip);
    runtime.markDataChanged();
  } on Object catch (exception) {
    // Without GPS the trip cannot be protected: roll back to keep data clean.
    await api.finishTrip(tripId);
    messenger.showSnackBar(SnackBar(content: Text('$exception')));
    return false;
  }
  for (final warning in (result['warnings'] as List?) ?? const []) {
    messenger.showSnackBar(SnackBar(content: Text(warning.toString())));
  }
  navigator.popUntil((route) => route.isFirst);
  unawaited(
    navigator.push(
      NavigationPage.route(
        api,
        runtime,
        trackingUrl: result['trackingUrl'] as String?,
      ),
    ),
  );
  return true;
}

/// RM/11 – live map, next turn (text + voice), drive stats, SOS (hold 3s),
/// rest, photo, note and finish.
class NavigationPage extends StatefulWidget {
  const NavigationPage({
    required this.api,
    required this.runtime,
    this.trackingUrl,
    super.key,
  });
  final RoadMateApi api;
  final TripRuntime runtime;
  final String? trackingUrl;

  static Route<void> route(
    RoadMateApi api,
    TripRuntime runtime, {
    String? trackingUrl,
  }) => MaterialPageRoute(
    builder: (_) =>
        NavigationPage(api: api, runtime: runtime, trackingUrl: trackingUrl),
  );

  @override
  State<NavigationPage> createState() => _NavigationPageState();
}

class _NavigationPageState extends State<NavigationPage> {
  bool finishing = false;
  late DateTime _now = DateTime.now();
  Timer? _clock;
  bool? _night;
  late String? trackingUrl =
      widget.trackingUrl ?? widget.runtime.trip?['trackingUrl'] as String?;

  TripRuntime get runtime => widget.runtime;

  @override
  void initState() {
    super.initState();
    unawaited(WakelockPlus.enable());
    runtime.addListener(_onRuntimeChanged);
    _clock = Timer.periodic(const Duration(minutes: 1), (_) {
      setState(() => _now = DateTime.now());
    });
  }

  @override
  void dispose() {
    _clock?.cancel();
    runtime.removeListener(_onRuntimeChanged);
    unawaited(WakelockPlus.disable());
    super.dispose();
  }

  void _onRuntimeChanged() {
    if (!runtime.isTracking && mounted && !finishing) {
      Navigator.of(context).maybePop();
    }
  }

  Future<void> _triggerSos() async {
    unawaited(SafetyAlarm.start());
    try {
      await runtime.raiseAlert('sos');
    } on Object catch (exception) {
      unawaited(SafetyAlarm.stop());
      if (mounted) {
        ScaffoldMessenger.of(context)
            .showSnackBar(SnackBar(content: Text('$exception')));
      }
      return;
    }
    if (mounted) {
      unawaited(Navigator.of(context).push(AlertActivePage.route(runtime)));
    }
  }

  Future<void> _rest() async {
    final minutes = await showModalBottomSheet<int>(
      context: context,
      builder: (context) => SafeArea(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const ListTile(
              title: Text(
                'Nghỉ chân trong',
                style: TextStyle(fontWeight: FontWeight.w800),
              ),
              subtitle: Text('Tạm tắt cảnh báo dừng lâu và phát hiện va chạm'),
            ),
            for (final (minutes, label) in const [
              (30, '30 phút'),
              (60, '1 giờ'),
              (120, '2 giờ'),
            ])
              ListTile(
                leading: const Icon(Icons.local_cafe_outlined),
                title: Text(label),
                onTap: () => Navigator.pop(context, minutes),
              ),
          ],
        ),
      ),
    );
    if (minutes == null || !mounted) return;
    await runtime.startRest(minutes);
    if (mounted) {
      unawaited(
        Navigator.of(context).push(RestModePage.route(widget.api, runtime)),
      );
    }
  }

  Future<void> _finish() async {
    final id = runtime.activeTripId;
    if (id == null) return;
    final confirm = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Kết thúc chuyến đi?'),
        content: const Text('RoadMate sẽ dừng ghi lộ trình và tạo tổng kết.'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Đi tiếp'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Kết thúc'),
          ),
        ],
      ),
    );
    if (confirm != true || !mounted) return;
    setState(() => finishing = true);
    final navigator = Navigator.of(context);
    final messenger = ScaffoldMessenger.of(context);
    try {
      await widget.api.finishTrip(id);
      await runtime.stopTracking();
      runtime.markDataChanged();
      unawaited(
        navigator.pushReplacement(
          MaterialPageRoute(
            builder: (_) => TripSummaryPage(api: widget.api, tripId: id),
          ),
        ),
      );
    } on Object catch (exception) {
      messenger.showSnackBar(SnackBar(content: Text('$exception')));
      if (mounted) setState(() => finishing = false);
    }
  }

  Future<void> _revoke(String id) async {
    if (!await _confirm(
      context,
      'Thu hồi link theo dõi?',
      'Thu hồi',
      detail: 'Người nhận sẽ không thể tiếp tục theo dõi bằng link này.',
    )) {
      return;
    }
    try {
      await widget.api._request('DELETE', '/trips/$id/tracking-link');
      runtime.updateActiveTrip(id, {'trackingUrl': null, 'liveShare': false});
      if (mounted) {
        setState(() => trackingUrl = null);
        _notice(context, 'Đã thu hồi link');
      }
    } catch (e) {
      if (mounted) _notice(context, e);
    }
  }

  Future<void> _share() async {
    final id = runtime.activeTripId;
    if (id == null) return;
    try {
      if (trackingUrl == null) {
        final link = await widget.api.createTrackingLink(id);
        trackingUrl = link['url'] as String? ?? link['token'] as String?;
        runtime.updateActiveTrip(id, {
          'trackingUrl': trackingUrl,
          'liveShare': true,
        });
      }
      if (trackingUrl == null) throw Exception('Chưa tạo được link theo dõi.');
      final url = trackingShareUrl(
        trackingUrl!,
        viewer: widget.api.trackingOrigin,
      );
      await SharePlus.instance.share(
        ShareParams(text: '$trackingSharePrefix $url'),
      );
      if (mounted) setState(() {});
    } on Object catch (exception) {
      if (mounted) {
        ScaffoldMessenger.of(context)
            .showSnackBar(SnackBar(content: Text('$exception')));
      }
    }
  }

  ThemeData get _rideTheme => (_night ?? (_now.hour < 6 || _now.hour >= 18))
      ? RoadMateTheme.dark()
      : RoadMateTheme.light();

  void _openTool(Widget page) {
    Navigator.of(context).push<void>(
      MaterialPageRoute(
        builder: (_) => Theme(data: _rideTheme, child: page),
      ),
    );
  }

  Future<void> _more() async {
    final tripId = runtime.activeTripId;
    if (tripId == null) return;
    final tools = <(IconData, String, VoidCallback)>[
      (
        Icons.cloud_outlined,
        'Thời tiết',
        () => _openTool(TripWeatherPage(api: widget.api, tripId: tripId)),
      ),
      (
        Icons.explore_outlined,
        'Tiện ích',
        () => _openTool(
          UtilityPage(api: widget.api, runtime: runtime, fromRide: true),
        ),
      ),
      (
        Icons.groups_outlined,
        'Đi nhóm',
        () => _openTool(
          Scaffold(
            appBar: AppBar(title: const Text('Nhóm của bạn')),
            body: GroupsPage(
              api: widget.api,
              runtime: runtime,
              showTitle: false,
            ),
          ),
        ),
      ),
      (Icons.local_cafe_outlined, 'Nghỉ chân', _rest),
      (
        Icons.backpack_outlined,
        'Hành lý',
        () => _openTool(InventoryPage(api: widget.api, tripId: tripId)),
      ),
      (
        Icons.schedule,
        'Đổi giờ về',
        () => _extendReturn(context, runtime, tripId),
      ),
      (
        Icons.signpost_outlined,
        'Tên đường',
        () => _openTool(_RoadInfo(runtime)),
      ),
      (
        Icons.photo_camera_outlined,
        'Chụp ảnh',
        () => MemoryCapture.photo(context, widget.api, tripId, runtime),
      ),
      (
        Icons.edit_note,
        'Ghi chú',
        () => MemoryCapture.note(context, widget.api, tripId, runtime),
      ),
    ];
    final action = await showModalBottomSheet<VoidCallback>(
      context: context,
      useSafeArea: true,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (sheet) => Theme(
        data: _rideTheme,
        child: Builder(
          builder: (context) {
            final colors = Theme.of(context).colorScheme;
            return Material(
              color: colors.surface,
              borderRadius: const BorderRadius.vertical(
                top: Radius.circular(24),
              ),
              clipBehavior: Clip.antiAlias,
              child: SafeArea(
                child: SingleChildScrollView(
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Container(
                        color: RoadMateColors.rideHeader,
                        padding: const EdgeInsets.fromLTRB(12, 10, 12, 12),
                        child: Column(
                          children: [
                            Container(
                              width: 36,
                              height: 4,
                              decoration: BoxDecoration(
                                color: Colors.white54,
                                borderRadius: BorderRadius.circular(4),
                              ),
                            ),
                            const SizedBox(height: 10),
                            Row(
                              spacing: 4,
                              children: [
                                for (final (value, label) in [
                                  (
                                    '${runtime.averageSpeedKmh.round()}',
                                    'TB km/h',
                                  ),
                                  (
                                    formatDistance(runtime.distanceMeters),
                                    'Đã đi',
                                  ),
                                  (
                                    formatMinutes(runtime.movingSeconds / 60),
                                    'Di chuyển',
                                  ),
                                  (
                                    formatMinutes(runtime.restSeconds / 60),
                                    'Nghỉ',
                                  ),
                                ])
                                  Expanded(
                                    child: MetricTile(
                                      value: value,
                                      label: label,
                                      inverted: true,
                                    ),
                                  ),
                              ],
                            ),
                          ],
                        ),
                      ),
                      Padding(
                        padding: const EdgeInsets.all(14),
                        child: LayoutBuilder(
                          builder: (_, box) {
                            final columns =
                                box.maxWidth < 280 ||
                                    MediaQuery.textScalerOf(context).scale(14) >
                                        18
                                ? 2
                                : 3;
                            return Wrap(
                              spacing: 8,
                              runSpacing: 8,
                              children: [
                                for (final (icon, title, run) in tools)
                                  SizedBox(
                                    width:
                                        (box.maxWidth - 8 * (columns - 1)) /
                                        columns,
                                    child: FilledButton.tonal(
                                      style: FilledButton.styleFrom(
                                        backgroundColor:
                                            colors.surfaceContainerLow,
                                        foregroundColor: colors.onSurface,
                                        padding: const EdgeInsets.symmetric(
                                          vertical: 12,
                                          horizontal: 3,
                                        ),
                                        shape: RoundedRectangleBorder(
                                          borderRadius: BorderRadius.circular(
                                            16,
                                          ),
                                        ),
                                      ),
                                      onPressed: () =>
                                          Navigator.pop(sheet, run),
                                      child: Column(
                                        mainAxisSize: MainAxisSize.min,
                                        children: [
                                          Icon(
                                            icon,
                                            color: colors.primary,
                                            size: 26,
                                          ),
                                          const SizedBox(height: 6),
                                          Text(
                                            title,
                                            textAlign: TextAlign.center,
                                            style: const TextStyle(
                                              fontWeight: FontWeight.w700,
                                              fontSize: 14,
                                            ),
                                          ),
                                        ],
                                      ),
                                    ),
                                  ),
                              ],
                            );
                          },
                        ),
                      ),
                      ListTile(
                        leading: Icon(
                          Icons.auto_awesome_rounded,
                          color: colors.primary,
                        ),
                        title: const Text('RoadMate AI'),
                        trailing: const Icon(Icons.chevron_right),
                        onTap: () => Navigator.pop<VoidCallback>(
                          sheet,
                          () => _openTool(
                            AssistantPage(
                              api: widget.api,
                              tripId: tripId,
                              tripTitle: runtime.trip?['title'] as String?,
                            ),
                          ),
                        ),
                      ),
                      ListTile(
                        leading: Icon(
                          Icons.share_outlined,
                          color: colors.primary,
                        ),
                        title: Text(
                          trackingUrl == null
                              ? 'Chia sẻ link theo dõi'
                              : 'Chia sẻ lại link theo dõi',
                        ),
                        trailing: const Icon(Icons.chevron_right),
                        onTap: () => Navigator.pop(sheet, _share),
                      ),
                      if (trackingUrl != null)
                        ListTile(
                          leading: const Icon(Icons.link_off),
                          title: const Text('Thu hồi link theo dõi'),
                          onTap: () => Navigator.pop<VoidCallback>(
                            sheet,
                            () => _revoke(tripId),
                          ),
                        ),
                      const Divider(height: 1),
                      const SectionLabel('Giao diện bản đồ'),
                      FittedBox(
                        child: SegmentedButton<bool?>(
                          segments: const [
                            ButtonSegment(value: null, label: Text('Tự động')),
                            ButtonSegment(value: false, label: Text('Ngày')),
                            ButtonSegment(value: true, label: Text('Đêm')),
                          ],
                          selected: {_night},
                          onSelectionChanged: (modes) {
                            if (mounted) setState(() => _night = modes.first);
                            Navigator.pop(sheet);
                          },
                        ),
                      ),
                      const SizedBox(height: 16),
                    ],
                  ),
                ),
              ),
            );
          },
        ),
      ),
    );
    if (mounted && runtime.activeTripId == tripId) action?.call();
  }

  @override
  Widget build(BuildContext context) {
    final night = _rideTheme.brightness == Brightness.dark;
    return Theme(
      data: _rideTheme,
      child: AnimatedBuilder(
        animation: runtime,
        builder: (context, _) {
          final ride = runtime.guidance;
          final eta = runtime.eta;
          final status = switch (true) {
            _ when runtime.alerts.active =>
              runtime.alerts.queued
                  ? 'Đang chờ gửi cảnh báo khẩn cấp'
                  : 'Cảnh báo khẩn cấp đang hoạt động',
            _ when runtime.sensorWarning != null => runtime.sensorWarning,
            _ when ride.rerouting => 'Đang tìm tuyến đường mới…',
            _ when ride.accuracy > 40 => 'GPS yếu · Đang chờ vị trí chính xác',
            _ when ride.offRoute => 'Đã lệch tuyến · Đang chờ cập nhật',
            _ when runtime.simulatedSpeedKmh != null => 'Tốc độ giả lập',
            _ when runtime.resting => 'Đang nghỉ',
            _ when runtime.lastError != null =>
              'Đang lưu offline (${runtime.pendingPoints} điểm)',
            _ => ride.warning,
          };
          final short = MediaQuery.sizeOf(context).height < 510;
          final remaining = runtime.remainingMinutes;
          return Scaffold(
            body: SafeArea(
              child: Column(
                children: [
                  _TurnCard(
                    ride: ride,
                    compact: short,
                    voiceEnabled: runtime.voiceEnabled,
                    onToggleVoice: () =>
                        runtime.setVoiceEnabled(!runtime.voiceEnabled),
                    onClose: () => Navigator.of(context).maybePop(),
                  ),
                  if (status != null)
                    Container(
                      color: RoadMateColors.amber,
                      width: double.infinity,
                      padding: const EdgeInsets.symmetric(
                        horizontal: 12,
                        vertical: 4,
                      ),
                      child: Text(
                        status,
                        maxLines: short ? 1 : 2,
                        overflow: TextOverflow.ellipsis,
                        textAlign: TextAlign.center,
                        style: const TextStyle(
                          color: RoadMateColors.ink,
                          fontWeight: FontWeight.bold,
                        ),
                      ),
                    ),
                  Expanded(
                    child: _RideMap(runtime: runtime, onSos: _triggerSos),
                  ),
                  LinearProgressIndicator(value: ride.fraction, minHeight: 4),
                  Padding(
                    padding: const EdgeInsets.symmetric(
                      horizontal: 6,
                      vertical: 4,
                    ),
                    child: Row(
                      children: [
                        IconButton.filledTonal(
                          tooltip: 'Kết thúc chuyến đi',
                          style: IconButton.styleFrom(
                            backgroundColor: const Color(0xffffe5e5),
                            foregroundColor: const Color(0xffb3261e),
                          ),
                          onPressed: finishing || !runtime.isTracking
                              ? null
                              : _finish,
                          icon: const Icon(Icons.close_rounded),
                        ),
                        Expanded(
                          child: GestureDetector(
                            onVerticalDragEnd: (event) {
                              if ((event.primaryVelocity ?? 0) < -50) _more();
                            },
                            onTap: _more,
                            child: Column(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                if (!short)
                                  Container(
                                    width: 30,
                                    height: 4,
                                    margin: const EdgeInsets.only(bottom: 3),
                                    decoration: BoxDecoration(
                                      color: Theme.of(context).dividerColor,
                                      borderRadius: BorderRadius.circular(4),
                                    ),
                                  ),
                                FittedBox(
                                  fit: BoxFit.scaleDown,
                                  child: Text(
                                    remaining == null
                                        ? 'Đang đi'
                                        : remaining < 60
                                        ? '${remaining.ceil()} phút'
                                        : formatMinutes(remaining),
                                    style: TextStyle(
                                      fontWeight: FontWeight.w900,
                                      fontSize: short ? 18 : 23,
                                      color: night
                                          ? RoadMateColors.primary
                                          : const Color(0xff067143),
                                    ),
                                  ),
                                ),
                                if (eta != null)
                                  FittedBox(
                                    fit: BoxFit.scaleDown,
                                    child: Text(
                                      '${formatDistance(ride.remaining)}  ·  Đến ${formatClock(eta)}',
                                      style: const TextStyle(
                                        fontWeight: FontWeight.w600,
                                      ),
                                    ),
                                  ),
                              ],
                            ),
                          ),
                        ),
                        IconButton.filledTonal(
                          tooltip: 'Thêm',
                          onPressed: _more,
                          icon: const Icon(Icons.more_horiz),
                        ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
          );
        },
      ),
    );
  }
}

IconData _maneuverIcon(Map<String, dynamic>? step) {
  final value = step?['maneuver']?.toString() ?? '';
  if (value.contains('uturn')) {
    return value.contains('right') ? Icons.u_turn_right : Icons.u_turn_left;
  }
  if (value.contains('roundabout')) {
    return value.contains('left')
        ? Icons.roundabout_left
        : Icons.roundabout_right;
  }
  if (value.contains('left')) return Icons.turn_left;
  if (value.contains('right')) return Icons.turn_right;
  return Icons.straight;
}

class _TurnCard extends StatelessWidget {
  const _TurnCard({
    required this.ride,
    required this.compact,
    required this.voiceEnabled,
    required this.onToggleVoice,
    required this.onClose,
  });

  final RideGuidance ride;
  final bool compact;
  final bool voiceEnabled;
  final VoidCallback onToggleVoice;
  final VoidCallback onClose;

  @override
  Widget build(BuildContext context) {
    final step = ride.next;
    final following = ride.following;
    final arrived = !ride.offRoute && (ride.remaining ?? double.infinity) < 15;
    final instruction = arrived
        ? 'Bạn đã đến điểm đích'
        : ride.offRoute
        ? 'Đang cập nhật chỉ đường'
        : step?['instruction']?.toString() ?? 'Đi theo tuyến màu xanh';
    return Material(
      color: RoadMateColors.rideHeader,
      child: Padding(
        padding: EdgeInsets.symmetric(vertical: compact ? 2 : 10),
        child: Row(
          children: [
            IconButton(
              tooltip: 'Thu nhỏ',
              onPressed: onClose,
              icon: const Icon(Icons.keyboard_arrow_down, color: Colors.white),
            ),
            Icon(
              arrived ? Icons.flag : _maneuverIcon(step),
              size: compact ? 30 : 42,
              color: Colors.white,
            ),
            const SizedBox(width: 8),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                mainAxisSize: MainAxisSize.min,
                children: [
                  if (!arrived && ride.turnDistance != null)
                    Text(
                      formatDistance(ride.turnDistance),
                      style: TextStyle(
                        color: Colors.white,
                        fontSize: compact ? 18 : 26,
                        height: 1.1,
                        fontWeight: FontWeight.w900,
                      ),
                    ),
                  Text(
                    instruction,
                    maxLines: compact ? 1 : 2,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyle(
                      color: Colors.white,
                      fontSize: compact ? 15 : 18,
                      fontWeight: FontWeight.w600,
                    ),
                  ),
                  if (following != null && !compact && !arrived)
                    Row(
                      children: [
                        const Text(
                          'Tiếp theo  ',
                          style: TextStyle(color: Colors.white70),
                        ),
                        Icon(
                          _maneuverIcon(following),
                          color: Colors.white,
                          size: 18,
                        ),
                        Expanded(
                          child: Text(
                            ' ${following['instruction']}',
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(color: Colors.white),
                          ),
                        ),
                      ],
                    ),
                ],
              ),
            ),
            IconButton(
              tooltip: voiceEnabled ? 'Tắt giọng nói' : 'Bật giọng nói',
              onPressed: onToggleVoice,
              icon: Icon(
                voiceEnabled ? Icons.volume_up : Icons.volume_off,
                color: Colors.white,
              ),
            ),
          ],
        ),
      ),
    );
  }
}
