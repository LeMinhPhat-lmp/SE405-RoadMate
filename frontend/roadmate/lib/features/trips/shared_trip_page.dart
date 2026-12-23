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
String trackingShareUrl(String url, {String? viewer}) {
  viewer ??= const String.fromEnvironment('ROAD_MATE_TRACKING_ORIGIN');
  if (viewer.isEmpty) return url;
  return '${_viewerOrigin(viewer)}/track/${extractTrackingToken(url)}';
}

String _viewerOrigin(String viewer) {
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
  return origin.origin;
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
    FocusManager.instance.primaryFocus?.unfocus();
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

  static bool _validPoint(LatLng point) =>
      point.latitude.abs() <= 85.051129 && point.longitude.abs() <= 180;

  static LatLng? _point(Map? data) {
    final lat = data?['lat'];
    final lng = data?['lng'];
    if (lat is! num || lng is! num) return null;
    final point = LatLng(lat.toDouble(), lng.toDouble());
    return _validPoint(point) ? point : null;
  }

  @override
  Widget build(BuildContext context) {
    final trip = _trip;
    final live = trip?['live'] as Map<String, dynamic>?;
    final destination = trip?['destination'] as Map<String, dynamic>?;
    final planned = decodePolyline(_route?['plannedPolyline'] as String?)
        .where(_validPoint)
        .toList();
    final traveled = ((_route?['points'] as List?) ?? const [])
        .whereType<Map>()
        .map(_point)
        .whereType<LatLng>()
        .toList();
    final current = _point(live);
    final destinationPoint = _point(destination);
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
    final finished = trip?['status'] == 'finished';
    final statusColor = stale
        ? RoadMateColors.warningText(context)
        : finished || current == null
        ? colors.onSurfaceVariant
        : colors.primary;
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
          Row(
            children: [
              DecoratedBox(
                decoration: BoxDecoration(
                  color: statusColor.withValues(alpha: .1),
                  borderRadius: BorderRadius.circular(20),
                ),
                child: Padding(
                  padding: const EdgeInsets.symmetric(
                    vertical: 5,
                    horizontal: 10,
                  ),
                  child: Row(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Icon(Icons.circle, color: statusColor, size: 8),
                      const SizedBox(width: 6),
                      Text(
                        status,
                        style: TextStyle(
                          color: statusColor,
                          fontWeight: FontWeight.w700,
                          fontSize: 12,
                        ),
                      ),
                    ],
                  ),
                ),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: Text(
                  trip['ownerName'] as String? ?? 'Người thân',
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: const TextStyle(fontWeight: FontWeight.bold),
                ),
              ),
            ],
          ),
          const SizedBox(height: 10),
          Text(
            trip['title'] as String? ?? 'Chuyến đi',
            maxLines: 2,
            overflow: TextOverflow.ellipsis,
            style: Theme.of(context).textTheme.titleLarge
                ?.copyWith(fontWeight: FontWeight.w800),
          ),
          const SizedBox(height: 5),
          Row(
            children: [
              Icon(Icons.location_on_outlined, size: 18, color: colors.primary),
              const SizedBox(width: 5),
              Expanded(
                child: Text(
                  destination?['name']?.toString() ?? 'Chưa có điểm đến',
                  style: TextStyle(color: colors.onSurfaceVariant),
                  maxLines: 2,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
            ],
          ),
          if (current == null)
            const ListTile(
              contentPadding: EdgeInsets.zero,
              leading: Icon(Icons.location_off),
              title: Text('Chưa nhận được vị trí trực tiếp.'),
            )
          else ...[
            const Divider(height: 24),
            Wrap(
              spacing: 16,
              runSpacing: 8,
              children: [
                if (live?['speed'] != null)
                  _metric(
                    Icons.speed_rounded,
                    '${(asDouble(live?['speed']) ?? 0).round()} km/h',
                  ),
                _metric(
                  Icons.battery_std_rounded,
                  live?['battery'] == null
                      ? 'Pin: --'
                      : 'Pin: ${live?['battery']}%',
                ),
                _metric(
                  live?['networkOk'] == true ? Icons.wifi : Icons.wifi_off,
                  live?['networkOk'] == true ? 'Có sóng' : 'Mất sóng',
                ),
              ],
            ),
            const SizedBox(height: 10),
            Text(
              '${stale ? 'Vị trí cũ · ' : ''}Cập nhật lúc ${_formatUpdatedAt(live?['updatedAt'])}',
              style: TextStyle(
                fontSize: 13,
                color: stale ? colors.error : colors.onSurfaceVariant,
              ),
            ),
          ],
          if (_routeFailed) const Text('Chưa cập nhật được đường đi.'),
          if (finished)
            const ListTile(
              leading: Icon(Icons.flag_outlined),
              title: Text('Chuyến đi đã kết thúc.'),
            ),
        ],
      ],
    );
    return Scaffold(
      appBar: AppBar(
        title: const Text('Theo dõi chuyến đi'),
        actions: [
          if (trip != null) ...[
            IconButton(
              tooltip: 'Cập nhật vị trí',
              onPressed: _loading ? null : _refresh,
              icon: const Icon(Icons.refresh),
            ),
            IconButton(
              tooltip: 'Xoá link',
              onPressed: _clear,
              icon: const Icon(Icons.link_off),
            ),
          ],
        ],
      ),
      body: SafeArea(
        child: !hasMap
            ? Center(
                child: SingleChildScrollView(
                  padding: const EdgeInsets.all(20),
                  child: ConstrainedBox(
                    constraints: const BoxConstraints(maxWidth: 480),
                    child: panel,
                  ),
                ),
              )
            : LayoutBuilder(
                builder: (context, box) {
                  final sideBySide =
                      box.maxWidth >= 840 ||
                      (box.maxWidth >= 580 && box.maxWidth > box.maxHeight);
                  // Only the trip info scrolls. The map owns all gestures in its viewport.
                  return Flex(
                    direction: sideBySide ? Axis.horizontal : Axis.vertical,
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      Expanded(
                        child: _TrackingMap(
                          key: ValueKey(_token),
                          current: current,
                          destination: destinationPoint,
                          planned: planned,
                          traveled: traveled,
                          stale: stale,
                        ),
                      ),
                      ConstrainedBox(
                        constraints: sideBySide
                            ? BoxConstraints.tightFor(
                                width: math.min(360, box.maxWidth * .44),
                              )
                            : BoxConstraints(maxHeight: box.maxHeight * .43),
                        child: Material(
                          color: colors.surface,
                          child: SingleChildScrollView(
                            padding: EdgeInsets.all(sideBySide ? 22 : 16),
                            child: panel,
                          ),
                        ),
                      ),
                    ],
                  );
                },
              ),
      ),
    );
  }

  Widget _metric(IconData icon, String value) => Row(
    mainAxisSize: MainAxisSize.min,
    children: [
      Icon(icon, size: 18, color: Theme.of(context).colorScheme.primary),
      const SizedBox(width: 5),
      Text(
        value,
        style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w700),
      ),
    ],
  );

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
