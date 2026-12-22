part of '../../main.dart';

final _trackingTokenPattern = RegExp(r'^[a-fA-F0-9]{32}$');

String? trackingTokenFromUri(Uri uri) {
  final segments = uri.pathSegments
      .where((segment) => segment.isNotEmpty)
      .toList();
  if (segments.length != 2 || segments.first != 'track') return null;
  final token = segments.last;
  return _trackingTokenPattern.hasMatch(token) ? token.toLowerCase() : null;
}

/// A hosted viewer can use its own domain even if the API still returns
/// a placeholder URL. Only the share token is carried across.
String trackingShareUrl(
  String url, {
  String viewer = const String.fromEnvironment('ROAD_MATE_TRACKING_ORIGIN'),
}) {
  if (viewer.isEmpty) return url;
  final origin = Uri.tryParse(viewer);
  if (origin == null ||
      origin.scheme != 'https' ||
      origin.host.isEmpty ||
      origin.userInfo.isNotEmpty ||
      origin.hasQuery ||
      origin.hasFragment ||
      (origin.path.isNotEmpty && origin.path != '/')) {
    throw const FormatException('Địa chỉ web theo dõi phải là tên miền HTTPS.');
  }
  return '${origin.origin}/track/${extractTrackingToken(url)}';
}

const trackingSharePrefix = 'Theo dõi chuyến đi RoadMate của mình:';

String extractTrackingToken(String input) {
  final text = input.trim();
  final value = text.startsWith(trackingSharePrefix)
      ? text.substring(trackingSharePrefix.length).trim()
      : text;
  if (_trackingTokenPattern.hasMatch(value)) return value.toLowerCase();

  final uri = Uri.tryParse(value);
  if (uri != null) {
    final segments = uri.pathSegments
        .where((segment) => segment.isNotEmpty)
        .toList();
    final trackingIndex = segments.indexOf('track');
    if (trackingIndex >= 0 &&
        trackingIndex == segments.length - 2 &&
        _trackingTokenPattern.hasMatch(segments.last)) {
      return segments.last.toLowerCase();
    }
  }
  throw const FormatException('Nhập link theo dõi RoadMate hợp lệ.');
}

class SharedTripPage extends StatefulWidget {
  const SharedTripPage({required this.api, this.initialToken, super.key});

  final RoadMateApi api;
  final String? initialToken;

  @override
  State<SharedTripPage> createState() => _SharedTripPageState();
}

class _SharedTripPageState extends State<SharedTripPage> {
  static const _refreshInterval = Duration(seconds: 10);

  final _linkController = TextEditingController();
  Timer? _refreshTimer;
  String? _token;
  Map<String, dynamic>? _trip;
  Map<String, dynamic>? _route;
  Object? _error;
  bool _loading = false;
  bool _unavailable = false;

  @override
  void initState() {
    super.initState();
    final token = widget.initialToken;
    if (token == null) return;
    _linkController.text = Uri.base.toString();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) unawaited(_trackToken(token));
    });
  }

  @override
  void dispose() {
    _refreshTimer?.cancel();
    _linkController.dispose();
    super.dispose();
  }

  Future<void> _startTracking() async {
    String token;
    try {
      token = extractTrackingToken(_linkController.text);
    } on FormatException catch (exception) {
      setState(() => _error = exception.message);
      return;
    }
    await _trackToken(token);
  }

  int _generation = 0;
  bool _routeFailed = false;

  void _clear() {
    _generation++;
    _refreshTimer?.cancel();
    _linkController.clear();
    setState(() {
      _token = null;
      _trip = null;
      _route = null;
      _loading = false;
      _unavailable = false;
      _routeFailed = false;
      _error = null;
    });
  }

  Future<void> _trackToken(String token) async {
    final generation = ++_generation;
    _refreshTimer?.cancel();
    setState(() {
      _token = token;
      _trip = null;
      _route = null;
      _error = null;
      _loading = false;
      _unavailable = false;
      _routeFailed = false;
    });
    await _refresh();
    if (mounted &&
        generation == _generation &&
        !_unavailable &&
        _trip?['status'] != 'finished') {
      _refreshTimer = Timer.periodic(
        _refreshInterval,
        (_) => unawaited(_refresh()),
      );
    }
  }

  Future<void> _refresh() async {
    final token = _token;
    final generation = _generation;
    if (token == null || _loading || !mounted) return;
    setState(() => _loading = true);
    try {
      final live = await widget.api.getPublicTracking(token);
      if (!mounted || generation != _generation) return;
      setState(() {
        _trip = live;
        _error = null;
        _unavailable = false;
      });
      if (live['status'] == 'finished') _refreshTimer?.cancel();
      try {
        final route = await widget.api.getPublicTrackingRoute(token);
        if (!mounted || generation != _generation) return;
        setState(() {
          _route = route;
          _routeFailed = false;
        });
      } on Object catch (e) {
        if (e is RoadMateApiException && e.statusCode == 404) rethrow;
        if (mounted && generation == _generation) {
          setState(() => _routeFailed = true);
        }
      }
    } on Object catch (e) {
      if (!mounted || generation != _generation) return;
      setState(() {
        _unavailable =
            e is RoadMateApiException && [403, 404, 410].contains(e.statusCode);
        if (_unavailable) {
          _trip = null;
          _route = null;
          _refreshTimer?.cancel();
        }
        _error = _unavailable
            ? 'Link theo dõi không còn khả dụng hoặc đã hết hạn.'
            : 'Không thể cập nhật. Kiểm tra kết nối và thử lại.';
      });
    } finally {
      if (mounted && generation == _generation) {
        setState(() => _loading = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final trip = _trip;
    final live = trip?['live'] as Map<String, dynamic>?;
    final destination = trip?['destination'] as Map<String, dynamic>?;
    final route = _route;
    final planned = decodePolyline(route?['plannedPolyline'] as String?);
    final traveled = ((route?['points'] as List?) ?? const [])
        .whereType<Map>()
        .map((point) {
          final lat = asDouble(point['lat']);
          final lng = asDouble(point['lng']);
          return lat == null || lng == null ? null : LatLng(lat, lng);
        })
        .whereType<LatLng>()
        .toList();
    final lat = asDouble(live?['lat']);
    final lng = asDouble(live?['lng']);
    final current = lat == null || lng == null ? null : LatLng(lat, lng);
    final destLat = asDouble(destination?['lat']);
    final destLng = asDouble(destination?['lng']);
    final destinationPoint = destLat == null || destLng == null
        ? null
        : LatLng(destLat, destLng);
    final alerts = (trip?['openAlerts'] as List?) ?? const [];
    final hasMap = current != null || planned.isNotEmpty || traveled.isNotEmpty;
    final status = switch (trip?['status']) {
      'active' => 'Đang đi',
      'finished' => 'Đã kết thúc',
      _ => 'Chưa khởi hành',
    };

    final colors = Theme.of(context).colorScheme;
    final updated = parseTime(live?['updatedAt']);
    final stale =
        trip?['status'] == 'active' &&
        live != null &&
        (updated == null ||
            DateTime.now().difference(updated) > const Duration(minutes: 2) ||
            _error != null);
    final wide = MediaQuery.sizeOf(context).width >= 900;
    final panel = Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        if (trip == null) ...[
          if (!_loading) ...[
            const SizedBox(height: 20),
            Icon(Icons.share_location_rounded, size: 58, color: colors.primary),
            const SizedBox(height: 14),
            Text(
              'Theo dõi người thân',
              textAlign: TextAlign.center,
              style: Theme.of(context).textTheme.headlineSmall
                  ?.copyWith(fontWeight: FontWeight.w800),
            ),
            const SizedBox(height: 18),
          ],
          TextField(
            controller: _linkController,
            keyboardType: TextInputType.url,
            autocorrect: false,
            decoration: InputDecoration(
              labelText: 'Link theo dõi',
              hintText: 'Dán link RoadMate được chia sẻ',
              prefixIcon: const Icon(Icons.link),
              suffixIcon: IconButton(
                tooltip: 'Xoá link',
                onPressed: _clear,
                icon: const Icon(Icons.clear),
              ),
            ),
            onSubmitted: (_) => _startTracking(),
          ),
          const SizedBox(height: 12),
          FilledButton.icon(
            onPressed: _loading ? null : _startTracking,
            icon: const Icon(Icons.location_searching),
            label: const Text('Mở chuyến được chia sẻ'),
          ),
          if (_loading)
            const Padding(
              padding: EdgeInsets.all(24),
              child: Center(child: CircularProgressIndicator()),
            ),
        ],
        if (_error != null) ErrorBanner('$_error'),
        if (trip != null) ...[
          Container(
            padding: const EdgeInsets.all(16),
            decoration: BoxDecoration(
              color: RoadMateColors.rideHeader,
              borderRadius: BorderRadius.circular(20),
            ),
            child: DefaultTextStyle.merge(
              style: const TextStyle(color: Colors.white, fontSize: 14),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    children: [
                      const Icon(Icons.route, color: Colors.white, size: 20),
                      const SizedBox(width: 8),
                      Expanded(
                        child: Text(
                          '${trip['ownerName'] ?? 'Người thân'} · $status',
                        ),
                      ),
                      IconButton(
                        tooltip: 'Cập nhật vị trí',
                        onPressed: _loading ? null : _refresh,
                        icon: const Icon(Icons.refresh, color: Colors.white),
                      ),
                    ],
                  ),
                  Text(
                    trip['title'] as String? ?? 'Chuyến đi',
                    style: const TextStyle(
                      fontSize: 23,
                      fontWeight: FontWeight.w800,
                    ),
                  ),
                  const SizedBox(height: 8),
                  Row(
                    children: [
                      const Icon(
                        Icons.flag_outlined,
                        color: Colors.white70,
                        size: 18,
                      ),
                      const SizedBox(width: 6),
                      Expanded(
                        child: Text(
                          destination?['name']?.toString() ??
                              'Chưa có điểm đến',
                        ),
                      ),
                    ],
                  ),
                ],
              ),
            ),
          ),
          if (alerts.isNotEmpty) ...[
            const SectionLabel('Cảnh báo đang hoạt động'),
            for (final alert in alerts.whereType<Map>())
              Card(
                color: colors.errorContainer,
                child: ListTile(
                  leading: Icon(
                    Icons.warning_amber_rounded,
                    color: colors.onErrorContainer,
                  ),
                  title: Text(
                    _alertLabel(alert['type'] as String?),
                    style: TextStyle(
                      color: colors.onErrorContainer,
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                ),
              ),
          ],
          if (live == null)
            const ListTile(
              leading: Icon(Icons.location_off),
              title: Text('Chưa nhận được vị trí trực tiếp.'),
            )
          else ...[
            const SizedBox(height: 12),
            Text(
              stale
                  ? 'Vị trí cũ · Cập nhật lúc ${_formatUpdatedAt(live['updatedAt'])}'
                  : 'Cập nhật lúc ${_formatUpdatedAt(live['updatedAt'])}',
              style: TextStyle(
                fontWeight: FontWeight.w700,
                color: stale ? colors.error : colors.onSurfaceVariant,
              ),
            ),
            const SizedBox(height: 6),
            Wrap(
              spacing: 6,
              runSpacing: 4,
              children: [
                Chip(
                  avatar: const Icon(Icons.battery_full, size: 18),
                  label: Text(
                    live['battery'] == null
                        ? 'Pin: --'
                        : 'Pin: ${live['battery']}%',
                  ),
                ),
                Chip(
                  avatar: Icon(
                    live['networkOk'] == true ? Icons.wifi : Icons.wifi_off,
                    size: 18,
                  ),
                  label: Text(
                    live['networkOk'] == true ? 'Có sóng' : 'Mất sóng',
                  ),
                ),
                if (live['speed'] != null)
                  Chip(
                    avatar: const Icon(Icons.speed, size: 18),
                    label: Text(
                      '${(asDouble(live['speed']) ?? 0).round()} km/h',
                    ),
                  ),
              ],
            ),
          ],
          if (_routeFailed) const Text('Chưa cập nhật được đường đi.'),
          if (trip['status'] == 'finished')
            const ListTile(
              leading: Icon(Icons.flag_outlined),
              title: Text('Chuyến đi đã kết thúc.'),
            ),
        ],
      ],
    );
    final map = ClipRRect(
      borderRadius: BorderRadius.circular(20),
      child: RoadMap(
        key: ValueKey((_token, planned.isNotEmpty, current != null)),
        route: planned,
        traveled: traveled,
        current: current,
        fitPoints: [if (planned.isEmpty) ...traveled, ?destinationPoint],
        extraMarkers: [
          if (destinationPoint != null)
            Marker(
              point: destinationPoint,
              width: 36,
              height: 36,
              child: const MapPin(label: 'Đ', color: RoadMateColors.coral),
            ),
        ],
      ),
    );
    return Scaffold(
      appBar: AppBar(
        title: const Text('Theo dõi chuyến đi'),
        actions: [
          if (trip != null)
            IconButton(
              tooltip: 'Xoá link',
              onPressed: _clear,
              icon: const Icon(Icons.link_off),
            ),
        ],
      ),
      body: SafeArea(
        child: Padding(
          padding: const EdgeInsets.all(14),
          child: wide && hasMap
              ? Row(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    SizedBox(
                      width: 360,
                      child: SingleChildScrollView(child: panel),
                    ),
                    const SizedBox(width: 16),
                    Expanded(child: map),
                  ],
                )
              : Align(
                  alignment: Alignment.topCenter,
                  child: ConstrainedBox(
                    constraints: const BoxConstraints(maxWidth: 640),
                    child: ListView(
                      children: [
                        panel,
                        if (hasMap) ...[
                          const SizedBox(height: 12),
                          SizedBox(height: 360, child: map),
                        ],
                      ],
                    ),
                  ),
                ),
        ),
      ),
    );
  }

  static String _formatUpdatedAt(Object? value) {
    final date = DateTime.tryParse(value?.toString() ?? '');
    if (date == null) return 'Chưa rõ';
    final local = date.toLocal();
    return '${local.hour.toString().padLeft(2, '0')}:${local.minute.toString().padLeft(2, '0')}';
  }

  static String _alertLabel(String? type) => switch (type) {
    'sos' => 'Tín hiệu SOS',
    'crash' => 'Có thể đã xảy ra va chạm',
    'idle' => 'Người đi chưa xác nhận an toàn',
    'lowBattery' || 'low_battery' => 'Pin yếu',
    'lostSignal' || 'lost_signal' => 'Mất tín hiệu',
    'lateReturn' => 'Về trễ',
    'offroute' || 'offRoute' || 'off_route' => 'Lệch tuyến',
    _ => 'Cảnh báo an toàn',
  };
}
