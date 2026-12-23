part of '../../main.dart';

enum _View { follow, north, explore }

class _RideMap extends StatefulWidget {
  const _RideMap({required this.runtime, required this.onSos});
  final TripRuntime runtime;
  final VoidCallback onSos;

  @override
  State<_RideMap> createState() => _RideMapState();
}

class _RideMapState extends State<_RideMap> with TickerProviderStateMixin {
  final _map = MapController();
  late final _motion = AnimationController(
    vsync: this,
    duration: const Duration(milliseconds: 950),
  )..addListener(_drawCamera);
  late final _transition = AnimationController(
    vsync: this,
    duration: const Duration(milliseconds: 600),
    value: 1,
  )..addListener(_drawCamera);
  final _rotation = ValueNotifier<double>(0);
  _View _view = _View.follow;
  bool _ready = false;
  bool _tilted = true;
  LatLng? _from, _to;
  double _fromHeading = 0, _toHeading = 0;
  double _fromZoom = 17, _toZoom = 17;
  MapCamera? _start, _overview;

  String? _groupId;
  Timer? _groupTimer;

  void _watchGroup() {
    final id = widget.runtime.tripGroupId;
    if (_groupId == id) return;
    _groupId = id;
    _groupTimer?.cancel();
    if (id == null) return;
    unawaited(widget.runtime.refreshRideGroup());
    _groupTimer = Timer.periodic(const Duration(seconds: 10), (_) {
      if (ModalRoute.of(context)?.isCurrent == false) return;
      setState(() {}); // Age the last known positions even during an outage.
      unawaited(widget.runtime.refreshRideGroup());
    });
  }

  RideGuidance get ride => widget.runtime.guidance;
  LatLng? get _point =>
      _from == null ? _to : _between(_from!, _to!, _motion.value);
  double get _heading =>
      _fromHeading + headingDelta(_fromHeading, _toHeading) * _motion.value;
  double get _zoom => _fromZoom + (_toZoom - _fromZoom) * _motion.value;

  @override
  void initState() {
    super.initState();
    _watchGroup();
    _updateTarget();
  }

  @override
  void didUpdateWidget(_RideMap oldWidget) {
    super.didUpdateWidget(oldWidget);
    _watchGroup();
    _updateTarget();
  }

  void _updateTarget() {
    final target = ride.rider ?? widget.runtime.latestPoint;
    if (target == null) return;
    final angle = ride.heading ?? 0;
    if (target == _to && angle == _toHeading && ride.zoom == _toZoom) return;
    final previous = _point;
    final jump = previous == null || metersBetween(previous, target) > 150;
    _from = jump ? target : previous;
    _fromHeading = jump ? angle : _heading;
    _fromZoom = jump ? ride.zoom : _zoom;
    _to = target;
    _toHeading = angle;
    _toZoom = ride.zoom;
    _motion.forward(from: 0);
  }

  void _drawCamera() {
    if (!_ready || (_view == _View.explore && _overview == null)) return;
    if (_point == null && _overview == null) return;
    final camera = _map.camera;
    final rotation = _view == _View.follow ? -_heading : 0.0;
    final radians = -rotation * math.pi / 180;
    final zoom = _overview?.zoom ?? _zoom;
    // Offset in rotated screen coordinates so more of the road is visible.
    final ahead = _view == _View.follow
        ? camera.nonRotatedSize.height * .15
        : 0;
    final center =
        _overview?.center ??
        camera.unprojectAtZoom(
          camera.projectAtZoom(_point!, zoom) +
              Offset(math.sin(radians) * ahead, -math.cos(radians) * ahead),
          zoom,
        );
    final t = Curves.easeInOut.transform(_transition.value);
    final start = _start;
    if (start != null && t < 1) {
      _map.moveAndRotate(
        _between(start.center, center, t),
        start.zoom + (zoom - start.zoom) * t,
        start.rotation + headingDelta(start.rotation, rotation) * t,
      );
    } else {
      _map.moveAndRotate(center, zoom, rotation);
      _overview = null;
    }
  }

  void _switch(_View mode, {MapCamera? overview}) {
    if (!_ready) return;
    final camera = _map.camera;
    final target = overview?.center ?? _point;
    final far = target != null && !camera.visibleBounds.contains(target);
    final zoomChange = ((overview?.zoom ?? _zoom) - camera.zoom).abs();
    _start = camera;
    _overview = overview;
    setState(() => _view = mode);
    if (far || zoomChange > 1) {
      // A full-route overview can be many zoom levels away from the rider.
      _transition.value = 1;
    } else {
      _transition.forward(from: 0);
    }
  }

  void _explore() {
    _transition.stop();
    _overview = null;
    if (_view != _View.explore) setState(() => _view = _View.explore);
  }

  void _showRoute() {
    if (!_ready || ride.points.length < 2) return;
    _fitPoints([...ride.points, ?_point]);
  }

  void _fitPoints(List<LatLng> points) {
    if (!_ready || points.isEmpty) return;
    final camera = _map.camera;
    final fit = CameraFit.coordinates(
      coordinates: points,
      padding: EdgeInsets.all(
        math.min(54, camera.nonRotatedSize.shortestSide / 5),
      ),
      minZoom: 3,
      maxZoom: 17,
    ).fit(camera.withRotation(0));
    _switch(_View.explore, overview: fit);
  }

  @override
  void dispose() {
    _ready = false;
    _groupTimer?.cancel();
    _motion.dispose();
    _transition.dispose();
    _map.dispose();
    _rotation.dispose();
    super.dispose();
  }

  Widget _rider() => AnimatedBuilder(
    animation: _motion,
    builder: (context, _) {
      final point = _point;
      if (point == null) return const SizedBox.shrink();
      return Stack(
        children: [
          if (ride.accuracy > 15)
            CircleLayer(
              circles: [
                CircleMarker(
                  point: widget.runtime.latestPoint ?? point,
                  radius: ride.accuracy,
                  useRadiusInMeter: true,
                  color: const Color(0x252977ff),
                  borderStrokeWidth: 1,
                  borderColor: const Color(0x802977ff),
                ),
              ],
            ),
          MarkerLayer(
            markers: [
              Marker(
                point: point,
                width: 46,
                height: 46,
                // flutter_map rotates this layer with the map. The rider's
                // geographic bearing cancels the camera rotation in follow mode.
                child: Transform.rotate(
                  key: const ValueKey('rider-arrow'),
                  angle: _heading * math.pi / 180,
                  child: DecoratedBox(
                    decoration: BoxDecoration(
                      color: const Color(0xff1261ed),
                      shape: BoxShape.circle,
                      border: Border.all(color: Colors.white, width: 3),
                      boxShadow: const [
                        BoxShadow(
                          color: Colors.black38,
                          blurRadius: 8,
                          offset: Offset(0, 3),
                        ),
                      ],
                    ),
                    child: const Icon(
                      Icons.navigation_rounded,
                      color: Colors.white,
                      size: 30,
                    ),
                  ),
                ),
              ),
            ],
          ),
        ],
      );
    },
  );

  Widget _mapLayers(bool dark, RideMembers riders, Widget tiles) {
    final trip = widget.runtime.trip;
    final behind = ride.behind;
    final ahead = ride.ahead;
    final turn = ride.turnPoint;
    final origin = trip == null ? null : _coordinate(trip['origin'] as Map);
    final destination = trip == null
        ? null
        : _coordinate(trip['destination'] as Map);
    final routeColor = dark ? const Color(0xff63adff) : const Color(0xff1867f6);
    return FlutterMap(
      mapController: _map,
      options: MapOptions(
        initialCenter: _point ?? origin ?? defaultMapCenter,
        initialZoom: _zoom,
        initialRotation: -_heading,
        minZoom: 3,
        maxZoom: 20,
        backgroundColor: dark ? RoadMateColors.ink : const Color(0xffe7e9ec),
        onMapReady: () {
          _ready = true;
          _drawCamera();
        },
        onPositionChanged: (_, gesture) {
          if (gesture) _explore();
        },
        onMapEvent: (event) {
          if (!mounted) return;
          if (event is MapEventRotateStart) _explore();
          _rotation.value = event.camera.rotation;
        },
      ),
      children: [
        tiles,
        PolylineLayer(
          polylines: [
            if (behind.length >= 2)
              Polyline(
                points: behind,
                color: const Color(0xff929da9),
                strokeWidth: 6,
              ),
            if (ahead.length >= 2)
              Polyline(
                points: ahead,
                color: routeColor,
                strokeWidth: 7,
                borderStrokeWidth: 2,
                borderColor: dark ? const Color(0xff133662) : Colors.white,
              ),
          ],
        ),
        MarkerLayer(
          rotate: true,
          markers: [
            if (origin != null &&
                ride.progress < 80 &&
                widget.runtime.distanceMeters < 80)
              Marker(
                point: origin,
                child: const MapPin(
                  label: 'A',
                  color: RoadMateColors.primaryDeep,
                ),
              ),
            for (var i = ride.visited; i < ride.stops.length; i++)
              Marker(
                point: ride.stops[i],
                child: MapPin(label: '${i + 1}', color: RoadMateColors.violet),
              ),
            if (destination != null)
              Marker(
                point: destination,
                width: 44,
                height: 44,
                alignment: Alignment.topCenter,
                child: const Icon(
                  Icons.location_pin,
                  size: 44,
                  color: Color(0xffdc3545),
                  shadows: [Shadow(color: Colors.white, blurRadius: 5)],
                ),
              ),
            if (turn != null && (ride.turnDistance ?? double.infinity) < 450)
              Marker(
                point: turn,
                width: 34,
                height: 34,
                child: CircleAvatar(
                  backgroundColor: routeColor,
                  child: Icon(
                    _maneuverIcon(ride.next),
                    color: Colors.white,
                    size: 25,
                  ),
                ),
              ),
          ],
        ),
        if (riders.others.isNotEmpty)
          MarkerLayer(
            rotate: true,
            markers: [
              for (final member in riders.others)
                Marker(
                  point: _coordinate(member),
                  width: 110,
                  height: 62,
                  alignment: Alignment.topCenter,
                  child: _NamedRider(member, riders),
                ),
            ],
          ),
        _rider(),
      ],
    );
  }

  Widget _control(String hint, Widget icon, VoidCallback pressed) => Material(
    color: Theme.of(context).colorScheme.surface,
    shape: const CircleBorder(),
    elevation: 3,
    child: IconButton(tooltip: hint, onPressed: pressed, icon: icon),
  );

  @override
  Widget build(BuildContext context) {
    final dark = Theme.of(context).brightness == Brightness.dark;
    final follow = _view == _View.follow;
    final riders = RideMembers(
      widget.runtime.groupSnapshot,
      widget.runtime.profile.me['id'] as String?,
      DateTime.now(),
    );
    return LayoutBuilder(
      builder: (context, box) {
        final compact = box.maxHeight < 320;
        final left = [
          _control(
            follow ? 'Hướng Bắc lên trên' : 'Theo hướng di chuyển',
            ValueListenableBuilder<double>(
              valueListenable: _rotation,
              builder: (_, rotation, _) => Transform.rotate(
                angle: rotation * math.pi / 180,
                child: const Icon(
                  Icons.navigation_rounded,
                  color: Color(0xffd33230),
                ),
              ),
            ),
            () => _switch(follow ? _View.north : _View.follow),
          ),
          if (ride.points.length > 1)
            _control('Toàn tuyến', const Icon(Icons.route), _showRoute),
          if (follow && !compact)
            _control(
              _tilted ? 'Bản đồ phẳng' : 'Nghiêng bản đồ',
              Text(
                _tilted ? '2D' : '3D',
                style: const TextStyle(fontWeight: FontWeight.bold),
              ),
              () => setState(() => _tilted = !_tilted),
            ),
        ];
        return Stack(
          fit: StackFit.expand,
          children: [
            // Tilt the map plane only. Overscan covers the receding far edge.
            // Keep the controls and text flat, and flatten while exploring.
            _MapSurface(
              statusPadding: EdgeInsets.fromLTRB(
                compact ? 124 : 68,
                _groupId == null ? 10 : 70,
                compact ? 10 : 68,
                0,
              ),
              mapBuilder: (tiles) => ClipRect(
                child: TweenAnimationBuilder<double>(
                  tween: Tween(end: follow && _tilted ? 1.0 : 0.0),
                  duration: const Duration(milliseconds: 360),
                  child: _mapLayers(dark, riders, tiles),
                  builder: (_, tilt, child) => Transform(
                    alignment: Alignment.center,
                    transform: Matrix4.identity()
                      ..setEntry(3, 2, .4 / math.max(1, box.maxHeight))
                      ..rotateX(-.38 * tilt)
                      ..scaleByDouble(1 + .14 * tilt, 1 + .24 * tilt, 1, 1),
                    child: child,
                  ),
                ),
              ),
            ),
            Positioned(
              top: 10,
              left: 10,
              child: Flex(
                direction: compact ? Axis.horizontal : Axis.vertical,
                spacing: 8,
                children: left,
              ),
            ),
            if (_groupId != null)
              Positioned(
                top: 10,
                left: compact ? 124 : 68,
                right: compact || box.maxHeight <= 410 ? 10 : 68,
                child: Center(
                  child: Material(
                    elevation: 3,
                    color: riders.distant.isEmpty
                        ? Theme.of(context).colorScheme.surface
                        : RoadMateColors.amber,
                    borderRadius: BorderRadius.circular(18),
                    child: TextButton.icon(
                      style: riders.distant.isEmpty
                          ? null
                          : TextButton.styleFrom(
                              foregroundColor: RoadMateColors.ink,
                            ),
                      onPressed: () => _fitPoints([
                        ?_point,
                        ...riders.others.map(_coordinate),
                      ]),
                      icon: Icon(
                        riders.distant.isEmpty
                            ? Icons.groups
                            : Icons.warning_amber_rounded,
                      ),
                      label: Text(
                        riders.summary,
                        maxLines: 2,
                        overflow: TextOverflow.ellipsis,
                        textAlign: TextAlign.center,
                        style: const TextStyle(
                          fontSize: 12,
                          fontWeight: FontWeight.bold,
                        ),
                      ),
                    ),
                  ),
                ),
              ),
            if (!compact && box.maxHeight > 410)
              Positioned(
                right: 10,
                top: 10,
                child: Column(
                  spacing: 8,
                  children: [
                    for (final delta in [1, -1])
                      _control(
                        delta > 0 ? 'Phóng to' : 'Thu nhỏ',
                        Icon(delta > 0 ? Icons.add : Icons.remove),
                        () {
                          _explore();
                          _map.move(
                            _map.camera.center,
                            _map.camera.zoom + delta,
                          );
                        },
                      ),
                  ],
                ),
              ),
            Positioned(
              bottom: 25,
              left: 10,
              child: Material(
                elevation: 3,
                shape: const CircleBorder(),
                child: SizedBox.square(
                  dimension: 66,
                  child: FittedBox(
                    fit: BoxFit.scaleDown,
                    child: Column(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        Text(
                          '${widget.runtime.currentSpeedKmh.round()}',
                          style: const TextStyle(
                            fontSize: 27,
                            height: 1,
                            fontWeight: FontWeight.w900,
                          ),
                        ),
                        const Text('km/h', style: TextStyle(fontSize: 11)),
                      ],
                    ),
                  ),
                ),
              ),
            ),
            Positioned(
              right: 10,
              bottom: 24,
              child: SosHoldButton(
                size: compact ? 62 : 72,
                onTriggered: widget.onSos,
              ),
            ),
            if (_view == _View.explore)
              Align(
                alignment: const Alignment(0, .81),
                child: FilledButton.icon(
                  icon: const Icon(Icons.my_location),
                  label: const Text('Định tâm'),
                  onPressed: () => _switch(_View.follow),
                ),
              ),
            const _MapCredit(),
          ],
        );
      },
    );
  }
}

class _NamedRider extends StatelessWidget {
  const _NamedRider(this.member, this.riders);
  final Map<String, dynamic> member;
  final RideMembers riders;

  @override
  Widget build(BuildContext context) {
    final name = member['name'] as String? ?? 'Thành viên';
    final stale = !GroupRules.isFresh(member, riders.now);
    final leader = GroupRules.isLeader(member);
    return Tooltip(
      message:
          '$name${leader ? " · trưởng đoàn" : ""} · ${formatAgo(GroupRules.locationTime(member), riders.now)}',
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          DecoratedBox(
            decoration: BoxDecoration(
              color: stale ? Colors.blueGrey : RoadMateColors.ink,
              borderRadius: BorderRadius.circular(8),
            ),
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
              child: Text(
                stale ? '$name · cũ' : name,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: const TextStyle(
                  color: Colors.white,
                  fontSize: 11,
                  fontWeight: FontWeight.bold,
                ),
              ),
            ),
          ),
          const SizedBox(height: 5),
          SizedBox.square(
            dimension: 34,
            child: _RiderMarker(
              name: name,
              leader: leader,
              straggler: riders.distant.contains(member),
              stale: stale,
              isMe: false,
            ),
          ),
        ],
      ),
    );
  }
}
