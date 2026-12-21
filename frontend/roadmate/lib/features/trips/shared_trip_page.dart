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

String extractTrackingToken(String input) {
  final value = input.trim();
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

  Future<void> _trackToken(String token) async {
    _refreshTimer?.cancel();
    setState(() {
      _token = token;
      _trip = null;
      _route = null;
      _error = null;
      _unavailable = false;
    });
    await _refresh();
    if (mounted && !_unavailable && _trip?['status'] != 'finished') {
      _refreshTimer = Timer.periodic(_refreshInterval, (_) {
        unawaited(_refresh());
      });
    }
  }

  Future<void> _refresh() async {
    final token = _token;
    if (token == null || _loading || !mounted) return;
    setState(() {
      _loading = true;
      _error = null;
    });
    try {
      final result = await Future.wait([
        widget.api.getPublicTracking(token),
        widget.api.getPublicTrackingRoute(token),
      ]);
      if (!mounted || token != _token) return;
      setState(() {
        _trip = result[0];
        _route = result[1];
        _unavailable = false;
      });
      if (_trip?['status'] == 'finished') _refreshTimer?.cancel();
    } on Object catch (exception) {
      if (!mounted || token != _token) return;
      final isUnavailable =
          exception is RoadMateApiException && exception.statusCode == 404;
      setState(() {
        _error = isUnavailable
            ? 'Link theo dõi không còn khả dụng hoặc đã hết hạn.'
            : exception;
        _unavailable = isUnavailable;
        if (isUnavailable) {
          _trip = null;
          _route = null;
        }
      });
      if (isUnavailable) _refreshTimer?.cancel();
    } finally {
      if (mounted) setState(() => _loading = false);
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

    return Scaffold(
      appBar: AppBar(title: const Text('Theo dõi chuyến được chia sẻ')),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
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
                onPressed: _linkController.clear,
                icon: const Icon(Icons.clear),
              ),
              border: const OutlineInputBorder(),
            ),
            onSubmitted: (_) => _startTracking(),
          ),
          const SizedBox(height: 8),
          FilledButton.icon(
            onPressed: _loading ? null : _startTracking,
            icon: const Icon(Icons.location_searching),
            label: const Text('Mở chuyến được chia sẻ'),
          ),
          if (_error != null) ...[
            const SizedBox(height: 12),
            ErrorBanner('$_error'),
          ],
          if (_loading && trip == null)
            const Padding(
              padding: EdgeInsets.all(32),
              child: Center(child: CircularProgressIndicator()),
            ),
          if (trip != null) ...[
            const SizedBox(height: 16),
            Card(
              child: ListTile(
                leading: const Icon(Icons.route, color: RoadMateColors.primary),
                title: Text(
                  trip['title'] as String? ?? 'Chuyến đi',
                  style: const TextStyle(fontWeight: FontWeight.w800),
                ),
                subtitle: Text(
                  '${trip['ownerName'] ?? 'Người thân'} · $status\n${destination?['name'] ?? 'Chưa có điểm đến'}',
                ),
                isThreeLine: true,
                trailing: IconButton(
                  tooltip: 'Cập nhật vị trí',
                  onPressed: _loading ? null : _refresh,
                  icon: const Icon(Icons.refresh),
                ),
              ),
            ),
            if (live == null)
              const Card(
                child: ListTile(
                  leading: Icon(Icons.location_off),
                  title: Text('Chưa nhận được vị trí trực tiếp.'),
                ),
              ),
            if (hasMap)
              SizedBox(
                height: 360,
                child: ClipRRect(
                  borderRadius: BorderRadius.circular(16),
                  child: RoadMap(
                    route: planned,
                    traveled: traveled,
                    current: current,
                    extraMarkers: [
                      if (destinationPoint != null)
                        Marker(
                          point: destinationPoint,
                          width: 34,
                          height: 34,
                          child: const MapPin(
                            label: 'Đ',
                            color: RoadMateColors.coral,
                          ),
                        ),
                    ],
                  ),
                ),
              ),
            if (live != null) ...[
              const SizedBox(height: 12),
              Wrap(
                spacing: 8,
                runSpacing: 8,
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
              Text(
                'Cập nhật lúc ${_formatUpdatedAt(live['updatedAt'])}. Tự làm mới mỗi 10 giây.',
                style: const TextStyle(color: RoadMateColors.muted),
              ),
            ],
            if (alerts.isNotEmpty) ...[
              const SectionLabel('Cảnh báo đang hoạt động'),
              for (final alert in alerts.whereType<Map>())
                Card(
                  color: RoadMateColors.danger.withValues(alpha: 0.08),
                  child: ListTile(
                    leading: const Icon(
                      Icons.warning_amber_rounded,
                      color: RoadMateColors.danger,
                    ),
                    title: Text(_alertLabel(alert['type'] as String?)),
                    subtitle: Text(
                      'Trạng thái: ${alert['status'] ?? 'active'}',
                    ),
                  ),
                ),
            ],
            if (trip['status'] == 'finished')
              const Card(
                child: ListTile(
                  leading: Icon(Icons.flag_outlined),
                  title: Text('Chuyến đi đã kết thúc.'),
                  subtitle: Text(
                    'Vị trí cuối vẫn có thể xem trong thời gian link còn hiệu lực.',
                  ),
                ),
              ),
          ],
        ],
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
    'offRoute' || 'off_route' => 'Lệch tuyến',
    _ => 'Cảnh báo an toàn',
  };
}
