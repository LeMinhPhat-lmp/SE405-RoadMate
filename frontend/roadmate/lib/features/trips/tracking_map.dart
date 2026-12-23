part of '../../main.dart';

/// The live fix and the route are separate requests. Neither a late route
/// nor a periodic refresh should undo a viewer's pan or zoom.
class _TrackingMap extends StatefulWidget {
  const _TrackingMap({
    required this.current,
    required this.destination,
    required this.planned,
    required this.traveled,
    required this.stale,
    super.key,
  });

  final LatLng? current, destination;
  final List<LatLng> planned, traveled;
  final bool stale;

  @override
  State<_TrackingMap> createState() => _TrackingMapState();
}

class _TrackingMapState extends State<_TrackingMap> {
  static const _riderZoom = 16.0;
  final _controller = MapController();
  bool _following = true;

  @override
  void didUpdateWidget(_TrackingMap oldWidget) {
    super.didUpdateWidget(oldWidget);
    final point = widget.current;
    if (!_following || point == null || point == oldWidget.current) return;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted || !_following || point != widget.current) return;
      _controller.move(point, _controller.camera.zoom);
    });
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  void _explore() {
    if (_following) setState(() => _following = false);
  }

  void _follow() {
    final point = widget.current;
    if (point == null) return;
    setState(() => _following = true);
    _controller.move(point, _riderZoom);
  }

  void _zoom(double delta) {
    _explore();
    final camera = _controller.camera;
    _controller.move(camera.center, camera.zoom + delta);
  }

  void _showRoute() {
    _explore();
    final points = [
      ...widget.planned,
      ...widget.traveled,
      ?widget.destination,
      ?widget.current,
    ];
    final size = _controller.camera.nonRotatedSize;
    // Keep the endpoints clear of the map controls in portrait and landscape.
    final padding = EdgeInsets.symmetric(
      horizontal: math.min(68, size.width / 5),
      vertical: math.min(108, size.height / 3),
    );
    _controller.fitCamera(
      CameraFit.coordinates(
        coordinates: points,
        padding: padding,
        minZoom: 4,
        maxZoom: _riderZoom,
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final current = widget.current;
    final destination = widget.destination;
    final hasRoute =
        widget.planned.length > 1 ||
        widget.traveled.length > 1 ||
        (destination != null && current != null);
    final colors = Theme.of(context).colorScheme;
    final dot = widget.stale ? Colors.blueGrey : const Color(0xff1867f6);

    return Stack(
      fit: StackFit.expand,
      children: [
        RoadMap(
          controller: _controller,
          tileStatusTop: hasRoute ? 70 : 14,
          options: MapOptions(
            initialCenter:
                current ??
                widget.traveled.lastOrNull ??
                widget.planned.firstOrNull ??
                destination ??
                defaultMapCenter,
            initialZoom: _riderZoom,
            minZoom: 4,
            maxZoom: 19,
            interactionOptions: const InteractionOptions(
              flags: InteractiveFlag.all & ~InteractiveFlag.rotate,
            ),
            onPositionChanged: (_, gesture) {
              if (gesture) _explore();
            },
          ),
          route: widget.planned,
          traveled: widget.traveled,
          extraMarkers: [
            if (destination != null)
              Marker(
                point: destination,
                width: 42,
                height: 42,
                alignment: Alignment.topCenter,
                child: const Icon(
                  Icons.location_on,
                  size: 42,
                  color: RoadMateColors.danger,
                  shadows: [Shadow(color: Colors.white, blurRadius: 5)],
                ),
              ),
            if (current != null)
              Marker(
                point: current,
                width: 48,
                height: 48,
                child: Semantics(
                  label: 'Vị trí người đi',
                  child: DecoratedBox(
                    decoration: BoxDecoration(
                      shape: BoxShape.circle,
                      color: dot.withValues(alpha: .18),
                    ),
                    child: Center(
                      child: Container(
                        width: 22,
                        height: 22,
                        decoration: BoxDecoration(
                          color: dot,
                          shape: BoxShape.circle,
                          border: Border.all(color: Colors.white, width: 3),
                          boxShadow: const [
                            BoxShadow(color: Colors.black26, blurRadius: 5),
                          ],
                        ),
                      ),
                    ),
                  ),
                ),
              ),
          ],
        ),
        if (hasRoute)
          Positioned(
            top: 14,
            left: 14,
            child: _mapButton(Icons.route_rounded, 'Toàn tuyến', _showRoute),
          ),
        Positioned(
          right: 14,
          top: 14,
          child: Material(
            elevation: 3,
            shadowColor: Colors.black38,
            color: colors.surface,
            borderRadius: BorderRadius.circular(16),
            child: Column(
              children: [
                IconButton(
                  style: IconButton.styleFrom(
                    minimumSize: const Size.square(48),
                  ),
                  tooltip: 'Phóng to',
                  icon: const Icon(Icons.add),
                  onPressed: () => _zoom(1),
                ),
                const SizedBox(width: 28, child: Divider(height: 1)),
                IconButton(
                  style: IconButton.styleFrom(
                    minimumSize: const Size.square(48),
                  ),
                  tooltip: 'Thu nhỏ',
                  icon: const Icon(Icons.remove),
                  onPressed: () => _zoom(-1),
                ),
              ],
            ),
          ),
        ),
        if (current != null)
          Positioned(
            left: 14,
            bottom: 28,
            child: _mapButton(
              _following ? Icons.gps_fixed : Icons.my_location,
              _following && !widget.stale ? 'Đang theo dõi' : 'Về vị trí',
              _follow,
              selected: _following && !widget.stale,
            ),
          ),
      ],
    );
  }

  Widget _mapButton(
    IconData icon,
    String label,
    VoidCallback action, {
    bool selected = false,
  }) {
    final colors = Theme.of(context).colorScheme;
    return ElevatedButton.icon(
      style: ElevatedButton.styleFrom(
        elevation: 3,
        shadowColor: Colors.black38,
        backgroundColor: selected ? RoadMateColors.rideHeader : colors.surface,
        foregroundColor: selected ? Colors.white : colors.onSurface,
        minimumSize: const Size(0, 48),
        padding: const EdgeInsets.symmetric(horizontal: 14),
      ),
      onPressed: action,
      icon: Icon(icon, size: 19),
      label: Text(label),
    );
  }
}
