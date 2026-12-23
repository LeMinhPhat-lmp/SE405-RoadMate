part of '../main.dart';

enum _TileStatus { loading, ready, failed, slow }

/// Shared basemap and network feedback. Navigation wraps just the tiles and
/// map features in its perspective transform so the controls stay flat.
class _MapSurface extends StatefulWidget {
  const _MapSurface({
    this.waitingForOrigin = false,
    this.statusPadding = const EdgeInsets.all(10),
    this.mapBuilder,
  });

  final bool waitingForOrigin;
  final EdgeInsets statusPadding;
  final Widget Function(Widget tiles)? mapBuilder;

  @override
  State<_MapSurface> createState() => _MapSurfaceState();
}

class _MapSurfaceState extends State<_MapSurface> {
  bool _cameraReady = false;
  Timer? _gpsWait;
  Timer? _slowLoad;
  final _waitingOn = <TileCoordinates>{};
  int _attempt = 0;
  _TileStatus _status = _TileStatus.loading;
  MapCamera? _camera;
  final _visible = <TileImage>{};
  bool _checkScheduled = false;

  @override
  void initState() {
    super.initState();
    // flutter_map fits routes after layout. Wait one frame so the first
    // requests use that fit, or the rider's offset in navigation.
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) setState(() => _cameraReady = true);
    });
    // Give a quick GPS fix the page transition to arrive before requesting
    // default-city tiles. A permission dialog or slow fix must not block the map.
    if (widget.waitingForOrigin) {
      _gpsWait = Timer(const Duration(milliseconds: 350), () {
        if (widget.waitingForOrigin) setState(() {});
      });
    }
  }

  @override
  void dispose() {
    _gpsWait?.cancel();
    _slowLoad?.cancel();
    super.dispose();
  }

  Widget _observeTile(BuildContext context, Widget child, TileImage tile) {
    final camera = MapCamera.of(context);
    if (camera != _camera) {
      _camera = camera;
      _visible.clear();
    }
    // Ignore tiles retained from previous zoom levels during transitions.
    if (tile.coordinates.z != camera.zoom.round().clamp(0, _MapTiles.maxZoom)) {
      return child;
    }
    _visible.add(tile);
    if (!_checkScheduled) {
      _checkScheduled = true;
      WidgetsBinding.instance.addPostFrameCallback((_) {
        _checkScheduled = false;
        if (mounted) _updateStatus();
      });
    }
    return child;
  }

  void _updateStatus() {
    final failed = _visible.any((tile) => tile.loadError);
    // The rider's camera moves continuously. Time the same missing tiles
    // across frames, without carrying a timeout into a different area.
    final pending = {
      for (final tile in _visible)
        if (!failed && tile.loadFinishedAt == null) tile.coordinates,
    };
    _waitingOn.retainAll(pending);
    if (_waitingOn.isEmpty) {
      _slowLoad?.cancel();
      _slowLoad = null;
      if (pending.isNotEmpty) {
        _waitingOn.addAll(pending);
        _slowLoad = Timer(const Duration(seconds: 8), () {
          setState(() => _status = _TileStatus.slow);
        });
      }
    }
    final _TileStatus next;
    if (failed) {
      next = _TileStatus.failed;
    } else if (_slowLoad?.isActive == false) {
      next = _TileStatus.slow;
    } else if (_visible.any((tile) => tile.readyToDisplay)) {
      next = _TileStatus.ready;
    } else {
      next = _TileStatus.loading;
    }
    if (next != _status) setState(() => _status = next);
  }

  void _retry() {
    // Detach stalled requests from Flutter's image cache, keeping good tiles.
    for (final tile in _visible) {
      if (tile.loadFinishedAt == null) unawaited(tile.imageProvider.evict());
    }
    _slowLoad?.cancel();
    _slowLoad = null;
    _waitingOn.clear();
    _visible.clear();
    setState(() {
      _attempt++;
      _status = _TileStatus.loading;
    });
  }

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final tiles = Stack(
      fit: StackFit.expand,
      children: [
        RepaintBoundary(child: CustomPaint(painter: _MapBackdrop(scheme))),
        if (_cameraReady &&
            (!widget.waitingForOrigin || _gpsWait?.isActive != true))
          _MapTiles(key: ValueKey(_attempt), tileBuilder: _observeTile),
      ],
    );
    return Stack(
      fit: StackFit.expand,
      children: [
        widget.mapBuilder?.call(tiles) ?? tiles,
        if (_status != _TileStatus.ready)
          Padding(
            padding: widget.statusPadding,
            child: Align(
              alignment: widget.mapBuilder == null
                  ? Alignment.topLeft
                  : Alignment.topCenter,
              // Avoid flashing the loading badge for a warm cache hit.
              child: TweenAnimationBuilder<double>(
                tween: Tween(begin: 0, end: 1),
                curve: const Interval(.45, 1),
                duration: const Duration(milliseconds: 280),
                builder: (_, value, child) =>
                    Opacity(opacity: value, child: child),
                child: _MapStatusBadge(status: _status, retry: _retry),
              ),
            ),
          ),
      ],
    );
  }
}

class _MapStatusBadge extends StatelessWidget {
  const _MapStatusBadge({required this.status, required this.retry});
  final _TileStatus status;
  final VoidCallback retry;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final loading = status == _TileStatus.loading;
    final label = switch (status) {
      _TileStatus.failed => 'Lỗi tải bản đồ · Thử lại',
      _TileStatus.slow => 'Tải chậm · Thử lại',
      _ => 'Đang tải bản đồ…',
    };
    return Semantics(
      liveRegion: true,
      child: Material(
        color: scheme.surface,
        shadowColor: Colors.black38,
        elevation: 2,
        shape: StadiumBorder(side: BorderSide(color: scheme.outlineVariant)),
        child: loading
            ? Padding(
                padding: const EdgeInsets.symmetric(
                  horizontal: 12,
                  vertical: 9,
                ),
                child: Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    Icon(
                      Icons.layers_outlined,
                      size: 18,
                      color: scheme.primary,
                    ),
                    const SizedBox(width: 6),
                    Flexible(
                      child: Text(
                        label,
                        overflow: TextOverflow.ellipsis,
                        style: Theme.of(context).textTheme.labelMedium,
                      ),
                    ),
                  ],
                ),
              )
            : TextButton.icon(
                onPressed: retry,
                icon: const Icon(Icons.refresh, size: 19),
                label: Text(
                  label,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
      ),
    );
  }
}

/// A subtle grid distinguishes missing tiles from real roads and water.
class _MapBackdrop extends CustomPainter {
  const _MapBackdrop(this.colors);
  final ColorScheme colors;

  @override
  void paint(Canvas canvas, Size size) {
    canvas.drawRect(
      Offset.zero & size,
      Paint()
        ..color = Color.alphaBlend(
          colors.primary.withValues(alpha: .06),
          colors.surfaceContainerLow,
        ),
    );
    final dot = Paint()..color = colors.primary.withValues(alpha: .18);
    for (double x = 10; x < size.width; x += 20) {
      for (double y = 10; y < size.height; y += 20) {
        canvas.drawCircle(Offset(x, y), 1, dot);
      }
    }
  }

  @override
  bool shouldRepaint(_MapBackdrop oldDelegate) => colors != oldDelegate.colors;
}

/// Keep one provider per mounted layer. Browsers supply their own User-Agent
/// and send the viewer origin via the page's referrer policy.
class _MapTiles extends StatefulWidget {
  const _MapTiles({required this.tileBuilder, super.key});

  static const maxZoom = 19;
  final TileBuilder tileBuilder;

  @override
  State<_MapTiles> createState() => _MapTilesState();
}

class _MapTilesState extends State<_MapTiles> {
  late final layer = TileLayer(
    urlTemplate: 'https://tile.openstreetmap.org/{z}/{x}/{y}.png',
    maxNativeZoom: _MapTiles.maxZoom,
    panBuffer: 0,
    tileBuilder: widget.tileBuilder,
    tileProvider: NetworkTileProvider(
      headers: {
        if (!kIsWeb) 'User-Agent': 'RoadMate (com.example.roadmate; +https://github.com/LeMinhPhat-lmp/SE405-RoadMate)',
      },
    ),
  );

  @override
  Widget build(BuildContext context) => ColorFiltered(
    colorFilter: Theme.of(context).brightness == Brightness.dark
        ? _nightTiles
        : _dayTiles,
    child: layer,
  );

  // Keep the route vivid while reducing the saturation of surrounding POIs.
  static const _dayTiles = ColorFilter.matrix([
    .72,
    .24,
    .04,
    0,
    0,
    .1,
    .86,
    .04,
    0,
    0,
    .1,
    .24,
    .66,
    0,
    0,
    0,
    0,
    0,
    1,
    0,
  ]);
  static const _nightTiles = ColorFilter.matrix([
    .22,
    -.88,
    -.14,
    0,
    215,
    -.28,
    -.37,
    -.14,
    0,
    222,
    -.28,
    -.88,
    .39,
    0,
    226,
    0,
    0,
    0,
    1,
    0,
  ]);
}
