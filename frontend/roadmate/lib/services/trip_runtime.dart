part of '../main.dart';

enum SafetyEventType { crash, idle, restEnded, offRoute, lowBattery }

class SafetyEvent {
  const SafetyEvent(this.type, {this.crash, this.stoppedFor, this.isOffRoute});
  final SafetyEventType type;
  final CrashEvent? crash;
  final Duration? stoppedFor;
  final bool? isOffRoute;
}

class RouteDeviationMonitor {
  static const triggerDistanceMeters = 100.0;
  static const recoveryDistanceMeters = 50.0;
  static const requiredDuration = Duration(seconds: 30);
  static const maxSampleGap = Duration(seconds: 15);

  DateTime? _outsideSince;
  DateTime? _insideSince;
  DateTime? _lastSampleAt;
  bool isOffRoute = false;

  /// Returns true on sustained deviation, false on sustained recovery.
  bool? update(double distanceMeters, DateTime sampleAt) {
    final previousSampleAt = _lastSampleAt;
    if (previousSampleAt != null &&
        (sampleAt.isBefore(previousSampleAt) ||
            sampleAt.difference(previousSampleAt) > maxSampleGap)) {
      _outsideSince = null;
      _insideSince = null;
    }
    _lastSampleAt = sampleAt;

    if (!isOffRoute) {
      if (distanceMeters <= triggerDistanceMeters) {
        _outsideSince = null;
        return null;
      }
      _outsideSince ??= sampleAt;
      if (sampleAt.difference(_outsideSince!) >= requiredDuration) {
        isOffRoute = true;
        _outsideSince = null;
        return true;
      }
      return null;
    }

    if (distanceMeters >= recoveryDistanceMeters) {
      _insideSince = null;
      return null;
    }
    _insideSince ??= sampleAt;
    if (sampleAt.difference(_insideSince!) >= requiredDuration) {
      isOffRoute = false;
      _insideSince = null;
      return false;
    }
    return null;
  }

  void reset() {
    _outsideSince = null;
    _insideSince = null;
    _lastSampleAt = null;
    isOffRoute = false;
  }
}

double distanceFromRouteMeters(LatLng point, List<LatLng> route) {
  if (route.isEmpty) return double.infinity;
  if (route.length == 1) return metersBetween(point, route.single);

  const metersPerDegree = 111320.0;
  final longitudeScale =
      metersPerDegree * math.cos(point.latitude * math.pi / 180);
  var nearestDistance = double.infinity;
  for (var index = 1; index < route.length; index++) {
    final start = route[index - 1];
    final end = route[index];
    final startX = (start.longitude - point.longitude) * longitudeScale;
    final startY = (start.latitude - point.latitude) * metersPerDegree;
    final deltaX = (end.longitude - start.longitude) * longitudeScale;
    final deltaY = (end.latitude - start.latitude) * metersPerDegree;
    final segmentLengthSquared = deltaX * deltaX + deltaY * deltaY;
    final projection = segmentLengthSquared == 0
        ? 0.0
        : (-(startX * deltaX + startY * deltaY) / segmentLengthSquared).clamp(
            0.0,
            1.0,
          );
    final distance = math.sqrt(
      math.pow(startX + projection * deltaX, 2) +
          math.pow(startY + projection * deltaY, 2),
    );
    if (distance < nearestDistance) nearestDistance = distance;
  }
  return nearestDistance;
}

bool isLowBatteryLevel(int? batteryLevel) =>
    batteryLevel != null && batteryLevel < 15;

/// Everything that runs while a trip is active: GPS recording, crash and
/// idle detection, emergency alerts, navigation progress and live stats.
/// Safety logic runs on the device so it keeps working offline.
class TripRuntime extends ChangeNotifier with WidgetsBindingObserver {
  TripRuntime(this.api) {
    WidgetsBinding.instance.addObserver(this);
    SafetyAlertController controller(String key) => SafetyAlertController(
      storageKey: key,
      api: api,
      positionProvider: _currentPosition,
      batteryProvider: () async => _tracker?.readBattery(),
      onLog: log,
    )..addListener(notifyListeners);
    // Advisory retries must never occupy the emergency queue or silence crash detection.
    alerts = controller('active_safety_alert');
    routeAlerts = controller('active_route_alert');
    batteryAlerts = controller('active_battery_alert');
    crashDetector = CrashDetector(onLog: log);
    incident = CrashIncident(alerts, onLog: log, onChanged: _incidentChanged);
  }

  final RoadMateApi api;
  TripTracker? _tracker;
  String? activeTripId;
  String? lastError;

  // Trip & route
  Map<String, dynamic>? trip;
  RideGuidance guidance = RideGuidance();
  final List<LatLng> traveled = [];
  final RouteDeviationMonitor _routeDeviationMonitor = RouteDeviationMonitor();
  bool _offRouteAlertPending = false;
  bool _batteryAlertCheckInProgress = false;

  // Live stats
  DateTime? startedAt;
  double distanceMeters = 0;
  int movingSeconds = 0;
  int restSeconds = 0;
  double maxSpeedKmh = 0;
  double currentSpeedKmh = 0;
  int _elapsedMillis = 0;
  DateTime? _lastSampleAt;
  LatLng? _lastPoint;

  // Safety
  late final SafetyAlertController alerts, routeAlerts, batteryAlerts;
  late final CrashDetector crashDetector;
  final IdleDetector idleDetector = IdleDetector();
  SafetyProfile profile = const SafetyProfile();
  StreamSubscription<AccelerometerEvent>? _accelerometer;
  Timer? _ticker;
  final StreamController<SafetyEvent> _events =
      StreamController<SafetyEvent>.broadcast();
  Stream<SafetyEvent> get events => _events.stream;
  late final CrashIncident incident;
  StreamSubscription<GyroscopeEvent>? _gyroscope;
  DateTime? _lastGyro, _lastAcceleration, _monitorStarted;
  String? recordedTrace;
  Position? _lastReliablePosition;
  String? get sensorWarning {
    final start = _monitorStarted;
    if (start == null || resting || alerts.active || incident.active) {
      return null;
    }
    if (simulatedSpeedKmh != null) return 'Giả lập · Tắt gửi cảnh báo va chạm';
    final now = DateTime.now();
    if (now.difference(_lastAcceleration ?? start).inSeconds >= 3) {
      return 'Mất gia tốc kế · Không phát hiện va chạm';
    }
    if (now.difference(_lastGyro ?? start).inSeconds >= 3) {
      return 'Mất con quay · Hạn chế phát hiện ngã';
    }
    if (now.difference(start).inSeconds > 5 &&
        crashDetector.reliability(now) != SpeedReliability.reliable) {
      return 'Thiếu tốc độ GPS · Phát hiện hạn chế';
    }
    return null;
  }

  bool _idlePromptOpen = false;

  // Voice guidance
  final FlutterTts _tts = FlutterTts();
  bool voiceEnabled = true;

  /// Group the active trip shares its live position with, if any.
  String? get tripGroupId => trip?['groupId'] as String?;

  Map<String, dynamic>? groupSnapshot;
  DateTime? _lastGroupUpdate;
  int _groupRevision = 0;
  bool _detachingClosed = false;

  Future<void> _detachClosedGroup(String groupId) async {
    if (_detachingClosed) return;
    final tripId = activeTripId;
    if (tripId == null) {
      setTripGroup(null);
      return;
    }
    _detachingClosed = true;
    try {
      await api.attachTripToGroup(tripId, null);
      if (tripId == activeTripId && tripGroupId == groupId) setTripGroup(null);
    } on Object {
      // Retry on the next group refresh. Never display closed-room locations.
    } finally {
      _detachingClosed = false;
    }
  }

  void _clearGroup() {
    _groupRevision++;
    groupSnapshot = null;
    _lastGroupUpdate = null;
  }

  void receiveGroup(Map<String, dynamic> value) {
    final id = tripGroupId;
    if (id == null || (value['groupId'] ?? value['id']) != id) return;
    if (value['status'] == 'closed') {
      _clearGroup();
      groupSnapshot = {'status': 'closed'};
      notifyListeners();
      unawaited(_detachClosedGroup(id));
      return;
    }
    _groupRevision++;
    groupSnapshot = value;
    _lastGroupUpdate = DateTime.now();
    notifyListeners();
  }

  // Heartbeats include group positions, but can be infrequent when stopped.
  // Keep the map current without letting an older GET replace a heartbeat.
  Future<void> refreshRideGroup() async {
    final id = tripGroupId;
    final last = _lastGroupUpdate;
    if (id == null ||
        (last != null &&
            DateTime.now().difference(last) < const Duration(seconds: 8))) {
      return;
    }
    final revision = ++_groupRevision;
    try {
      final data = await api.getGroup(id);
      if (revision == _groupRevision) receiveGroup(data);
    } on RoadMateApiException catch (e) {
      if (revision == _groupRevision && [403, 404].contains(e.statusCode)) {
        setTripGroup(null);
      }
    } on Object {
      // Retain the timestamped positions until they age out.
    }
  }

  /// Records that the active trip was attached to (or detached from) a
  /// group, so the group screens show the right state without a reload.
  void setTripGroup(String? groupId) {
    final current = trip;
    if (current == null) return;
    _clearGroup();
    final id = activeTripId;
    if (id != null && tripGroupId != groupId) {
      unawaited(
        SharedPreferences.getInstance().then(
          (p) => p.remove('crash_group_$id'),
        ),
      );
    }
    updateActiveTrip(activeTripId, {'groupId': groupId});
  }

  void updateActiveTrip(String? tripId, Map<String, dynamic> fields) {
    if (activeTripId != tripId || trip == null) return;
    trip = {...trip!, ...fields};
    final id = activeTripId;
    if (id != null) {
      unawaited(
        SharedPreferences.getInstance().then((prefs) {
          if (id == activeTripId) {
            prefs.setString('active_trip_$id', jsonEncode(trip));
          }
        }),
      );
    }
    notifyListeners();
  }

  /// Bumped after a trip starts or finishes so screens reload their data.
  int dataVersion = 0;

  void markDataChanged() {
    dataVersion++;
    notifyListeners();
  }

  // Debug Simulator
  double? simulatedSpeedKmh;
  final List<String> logs = [];

  bool get isTracking => _tracker?.running == true;
  Position? get latestPosition => _tracker?.latest;
  LatLng? get latestPoint {
    final position = latestPosition;
    return position == null
        ? null
        : LatLng(position.latitude, position.longitude);
  }

  int? get batteryLevel => _tracker?.batteryLevel;
  int get pendingPoints => _tracker?.pendingCount ?? 0;
  bool get simulatedOffline => _tracker?.simulatedOffline ?? false;

  List<String> get alertContactIds =>
      ((trip?['alertContactIds'] as List?) ?? const [])
          .map((id) => id.toString())
          .toList();

  List<Map<String, dynamic>> get recipients =>
      profile.recipients(alertContactIds);

  DateTime? get restUntil => idleDetector.restUntil;
  bool get resting => idleDetector.isResting(DateTime.now());

  double get averageSpeedKmh =>
      movingSeconds == 0 ? 0 : distanceMeters / movingSeconds * 3.6;

  void log(String message) {
    final now = DateTime.now();
    final stamp =
        '${formatClock(now)}:${now.second.toString().padLeft(2, '0')}';
    logs.insert(0, '$stamp $message');
    if (logs.length > 60) logs.removeLast();
    debugPrint('RoadMate safety: $message');
  }

  Future<void> restore() async {
    unawaited(_loadVoicePreference());
    final prefs = await SharedPreferences.getInstance();
    final saved = prefs.getString(alerts.storageKey);
    if (saved != null) {
      final target = switch (jsonDecode(saved)['type']) {
        'lowBattery' => batteryAlerts,
        'offroute' => routeAlerts,
        _ => null,
      };
      if (target != null && await prefs.setString(target.storageKey, saved)) {
        await prefs.remove(alerts.storageKey);
      }
    }
    await Future.wait([
      alerts.restore(),
      routeAlerts.restore(),
      batteryAlerts.restore(),
    ]);
    final tripId = prefs.getString('active_trip_id');
    await incident.restore(tripId);
    if (tripId == null || isTracking) return;
    try {
      await startTracking(tripId);
    } catch (exception) {
      lastError = exception.toString();
      if (!incident.active) await prefs.remove('active_trip_id');
      notifyListeners();
    }
  }

  Future<void> _loadVoicePreference() async {
    final prefs = await SharedPreferences.getInstance();
    voiceEnabled = prefs.getBool('voice_guidance') ?? true;
    try {
      await _tts.setLanguage('vi-VN');
      await _tts.setSpeechRate(0.5);
    } on Object {
      // TTS engine without Vietnamese: keep default voice.
    }
  }

  Future<void> setVoiceEnabled(bool value) async {
    voiceEnabled = value;
    final prefs = await SharedPreferences.getInstance();
    await prefs.setBool('voice_guidance', value);
    if (!value) await _tts.stop();
    notifyListeners();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) incident.checkDeadline();
    if (state == AppLifecycleState.paused ||
        state == AppLifecycleState.inactive) {
      unawaited(_tracker?.flush());
    }
  }

  /// Starts recording and safety monitoring for [tripId]. [tripData] avoids
  /// an extra request when the caller already has the trip.
  Future<void> startTracking(
    String tripId, {
    Map<String, dynamic>? tripData,
  }) async {
    await _tracker?.stop();
    _stopSafetyMonitoring();
    if (activeTripId != null && activeTripId != tripId) {
      await incident.dismiss();
    }
    _routeDeviationMonitor.reset();
    _routeDeviationMonitor.isOffRoute =
        routeAlerts.tripId == tripId && !routeAlerts.resolutionPending;
    _offRouteAlertPending = false;
    final tracker = TripTracker(
      api: api,
      tripId: tripId,
      onPosition: _onPosition,
      onGroup: (value) {
        if (_tracker != null && activeTripId == tripId) receiveGroup(value);
      },
      onError: (exception) {
        lastError = exception.toString();
        notifyListeners();
      },
    );
    await tracker.start();
    _clearGroup();
    trip = tripData;
    _tracker = tracker;
    activeTripId = tripId;
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString('active_trip_id', tripId);
    _restoreStats(prefs, tripId);
    lastError = null;
    final cached = prefs.getString('active_trip_$tripId');
    final context =
        tripData ?? (cached == null ? null : jsonDecode(cached) as Map);
    idleDetector.restUntil = parseTime(context?['restUntil']);
    crashDetector.thresholdG = crashThresholdG(
      context?['crashSensitivity'] as String?,
    );
    _startSafetyMonitoring();
    notifyListeners();
    unawaited(_loadTripContext(tripId, tripData));
  }

  Future<void> _loadTripContext(
    String tripId,
    Map<String, dynamic>? tripData,
  ) async {
    final tracker = _tracker;
    final prefs = await SharedPreferences.getInstance();
    if (tracker != _tracker) return;
    try {
      final loaded = tripData ?? await api.getTrip(tripId);
      if (tracker != _tracker) return;
      trip = loaded;
      await prefs.setString('active_trip_$tripId', jsonEncode(trip));
    } on Object {
      if (tracker != _tracker) return;
      final cached = prefs.getString('active_trip_$tripId');
      if (cached != null) {
        trip = Map<String, dynamic>.from(jsonDecode(cached) as Map);
      }
    }
    final loadedProfile = await SafetyProfile.load(api);
    if (tracker != _tracker) return;
    profile = loadedProfile;
    final current = trip;
    if (current != null) {
      idleDetector.idleMinutes =
          (current['idleMinutes'] as num?)?.toInt() ??
          (profile.me['idleMinutes'] as num?)?.toInt() ??
          15;
      crashDetector.thresholdG = crashThresholdG(
        current['crashSensitivity'] as String? ??
            profile.me['crashSensitivity'] as String?,
      );
      idleDetector.plannedStops = ((current['waypoints'] as List?) ?? const [])
          .map((item) => Map<String, dynamic>.from(item as Map))
          .map(
            (waypoint) => PlannedStop(
              point: LatLng(
                asDouble(waypoint['lat'])!,
                asDouble(waypoint['lng'])!,
              ),
              stayMinutes: (waypoint['plannedStayMin'] as num?)?.toInt() ?? 30,
            ),
          )
          .toList();
      // Local detours affect guidance only, never the saved itinerary or safety thresholds.
      var stops = idleDetector.plannedStops.map((s) => s.point).toList();
      final cachedSteps = prefs.getString('trip_steps_$tripId');
      if (cachedSteps != null) {
        try {
          final cached = jsonDecode(cachedSteps);
          if (cached is Map && cached['navigationStops'] is List) {
            stops = (cached['navigationStops'] as List)
                .cast<Map>()
                .map(_coordinate)
                .toList();
          }
        } on Object {
          await prefs.remove('trip_steps_$tripId');
          if (tracker != _tracker) return;
        }
      }
      guidance = RideGuidance(stops: stops)
        ..visited = (prefs.getInt('visited_$tripId') ?? 0).clamp(
          0,
          stops.length,
        )
        ..setRoute(
          decodePolyline(current['plannedPolyline'] as String?),
          minutes: asDouble(current['etaMinutes']),
        );
      final fix = latestPosition;
      if (fix != null) guidance.update(fix, currentSpeedKmh);
      final restUntil = parseTime(current['restUntil']);
      if (restUntil != null && restUntil.isAfter(DateTime.now())) {
        idleDetector.restUntil = restUntil;
      }
      startedAt ??= parseTime(current['startTime']) ?? DateTime.now();
      notifyListeners();
      await _loadSteps(tripId, current);
    }
  }

  Future<Map<String, dynamic>> _directions(
    Map<String, dynamic> current,
    LatLng origin,
    List<LatLng> stops,
  ) {
    final destination = _coordinate(current['destination'] as Map);
    return api.getDirections(
      originLat: origin.latitude,
      originLng: origin.longitude,
      destinationLat: destination.latitude,
      destinationLng: destination.longitude,
      waypoints: [
        for (final stop in stops) {'lat': stop.latitude, 'lng': stop.longitude},
      ],
      avoidHighway: current['avoidHighway'] == true,
      avoidToll: current['avoidToll'] == true,
    );
  }

  Future<void> _loadSteps(String tripId, Map<String, dynamic> current) async {
    final ride = guidance;
    final prefs = await SharedPreferences.getInstance();
    final key = 'trip_steps_$tripId';
    try {
      final cached = prefs.getString(key);
      final data = cached != null
          ? jsonDecode(cached)
          : await _directions(
              current,
              _coordinate(current['origin'] as Map),
              ride.stops,
            );
      if (ride != guidance || ride._attempt != null) return;
      // Older versions cached only the list of steps.
      if (data is Map && (ride.points.isEmpty || data['rerouted'] == true)) {
        ride.setRoute(
          decodePolyline(data['polyline'] as String?),
          minutes: asDouble(data['etaMinutes']),
        );
        ride.warning = (data['warnings'] as List?)?.firstOrNull?['message']
            ?.toString();
      }
      final steps = data is List ? data : data['steps'] as List? ?? [];
      ride.setSteps(steps.cast<Map<String, dynamic>>());
      notifyListeners();
      if (cached == null) await prefs.setString(key, jsonEncode(data));
    } on Object catch (exception) {
      log('turn-by-turn unavailable: $exception');
    }
  }

  String _routeCache(Map<String, dynamic> route, RideGuidance ride) =>
      jsonEncode({
        ...route,
        'rerouted': true,
        'navigationStops': [
          for (final p in ride.stops) {'lat': p.latitude, 'lng': p.longitude},
        ],
      });

  Future<void> addNavigationStop(
    LatLng stop, {
    required bool Function() isCurrent,
  }) async {
    final previous = guidance;
    final id = activeTripId;
    final current = trip;
    final visited = previous.visited;
    final pending = previous.pendingStops;
    if (id == null ||
        current == null ||
        !isTracking ||
        previous.rerouting ||
        resting) {
      throw StateError(
        'Chưa thể đổi lộ trình. Hãy thử lại khi đang dẫn đường.',
      );
    }
    if (pending.length >= 8) throw StateError('Đã đủ 8 điểm dừng phía trước.');
    if (pending.any((p) => metersBetween(stop, p) <= 35) ||
        metersBetween(stop, _coordinate(current['destination'] as Map)) <= 35) {
      throw StateError('Địa điểm này đã có trong lộ trình.');
    }
    final last = latestPosition;
    final fix =
        last != null &&
            last.accuracy <= 40 &&
            DateTime.now().difference(last.timestamp).inSeconds < 30
        ? last
        : await currentPositionWithPermission();
    if (fix.accuracy > 40) {
      throw StateError('GPS chưa đủ chính xác. Hãy thử lại.');
    }
    bool valid() =>
        isCurrent() &&
        isTracking &&
        activeTripId == id &&
        guidance == previous &&
        previous.visited == visited &&
        !resting;
    if (!valid()) throw StateError('Chuyến đi đã thay đổi. Hãy thử lại.');
    final origin = LatLng(fix.latitude, fix.longitude);
    final route = await _directions(current, origin, [stop, ...pending]);
    final points = decodePolyline(route['polyline'] as String?);
    if (points.length < 2) {
      throw StateError('Không tìm được đường. Lộ trình cũ vẫn được giữ.');
    }
    final next =
        RideGuidance(stops: [...previous.stops.take(visited), stop, ...pending])
          ..visited = visited
          ..setRoute(points, minutes: asDouble(route['etaMinutes']))
          ..setSteps(
            (route['steps'] as List? ?? []).cast<Map<String, dynamic>>(),
          )
          ..warning = (route['warnings'] as List?)?.firstOrNull?['message']
              ?.toString()
          ..update(latestPosition ?? fix, currentSpeedKmh);
    final prefs = await SharedPreferences.getInstance();
    if (!valid()) throw StateError('Chuyến đi đã thay đổi. Hãy thử lại.');
    final cache = _routeCache(route, next);
    guidance = next;
    notifyListeners();
    try {
      await Future.wait([
        prefs.setString('trip_steps_$id', cache),
        prefs.setInt('visited_$id', next.visited),
      ]);
    } on Object {
      log('Cannot persist local navigation stop');
    }
  }

  Future<void> _reroute(RideGuidance ride, LatLng origin, DateTime now) async {
    final id = activeTripId;
    final current = trip;
    if (current == null || id == null || simulatedOffline || resting) return;
    try {
      late Map<String, dynamic> route;
      final changed = await ride.reroute(now, () async {
        // Preserve unsaved detours. The server only knows the original waypoints.
        final saved = _rows(current['waypoints']).map(_coordinate).toList();
        if (saved.length != ride.stops.length ||
            !saved.asMap().entries.every((e) => ride.stops[e.key] == e.value)) {
          return route = await _directions(current, origin, ride.pendingStops);
        }
        final result = await api._request(
          'POST',
          '/trips/$id/route',
          body: {
            'from': {'lat': origin.latitude, 'lng': origin.longitude},
            'passedWaypoints': ride.visited,
            'vehicle': 'motorbike',
          },
        );
        return route = result['route'];
      });
      if (ride != guidance) return;
      notifyListeners();
      if (!changed) return;
      final prefs = await SharedPreferences.getInstance();
      if (ride == guidance) {
        await prefs.setString('trip_steps_$id', _routeCache(route, ride));
      }
    } on Object catch (exception) {
      if (ride != guidance) return;
      log('reroute unavailable: $exception');
      notifyListeners();
    }
  }

  bool get _monitoring =>
      isTracking && !resting && !alerts.active && !incident.active;

  void _startSafetyMonitoring() {
    _monitorStarted = DateTime.now();
    _lastAcceleration = _lastGyro = null;
    crashDetector.enabled = _monitoring;
    _accelerometer =
        accelerometerEventStream(samplingPeriod: SensorInterval.gameInterval)
            .listen(
              _onAcceleration,
              onError: (Object error) => log('accelerometer: $error'),
            );
    _gyroscope =
        gyroscopeEventStream(samplingPeriod: SensorInterval.gameInterval)
            .listen((event) {
              if (!_monitoring || !_live(event.timestamp)) return;
              _lastGyro = event.timestamp;
              crashDetector.addGyroscope(
                event.x,
                event.y,
                event.z,
                event.timestamp,
              );
            }, onError: (Object error) => log('gyroscope: $error'));
    _ticker = Timer.periodic(const Duration(seconds: 5), (_) => _tick());
  }

  void _stopSafetyMonitoring() {
    unawaited(_accelerometer?.cancel());
    unawaited(_gyroscope?.cancel());
    _accelerometer = null;
    _gyroscope = null;
    _monitorStarted = null;
    _lastReliablePosition = null;
    _ticker?.cancel();
    _ticker = null;
    simulatedSpeedKmh = null;
    crashDetector.reset();
    crashDetector.trace.recording = false;
    recordedTrace = null;
  }

  bool _live(DateTime timestamp) {
    final age = DateTime.now().difference(timestamp).inMilliseconds;
    return age >= -100 && age <= 3000;
  }

  void _onAcceleration(AccelerometerEvent event) {
    crashDetector.enabled = _monitoring;
    if (!_monitoring || !_live(event.timestamp)) return;
    _lastAcceleration = event.timestamp;
    final crash = crashDetector.addAcceleration(
      event.x,
      event.y,
      event.z,
      event.timestamp,
    );
    if (crash != null) _emitCrash(crash);
  }

  void _emitCrash(CrashEvent crash) {
    final id = activeTripId;
    if (id == null || !_monitoring) return;
    final trace = crashDetector.trace;
    if (trace.recording && trace.hasSamples) {
      recordedTrace = trace.export(crashDetector.thresholdG, 'unverified');
      trace.recording = false;
    }
    unawaited(
      incident.begin(
        id,
        crash,
        fallback: _lastReliablePosition,
        simulate: simulatedSpeedKmh != null,
      ),
    );
  }

  void _incidentChanged() {
    final event = incident.event;
    if (event == null) {
      crashDetector.reset();
      unawaited(SafetyAlarm.stop());
      unawaited(NotificationService.cancelCrash());
    } else if (!incident.sending) {
      _idlePromptOpen = false;
      crashDetector.enabled = false;
      final emergency = event.risk == CrashRisk.emergency;
      if (emergency) {
        unawaited(SafetyAlarm.start());
      } else {
        unawaited(SafetyAlarm.pulse());
      }
      _speak('RoadMate nghi ngờ xảy ra sự cố. Bạn có ổn không?');
      unawaited(
        NotificationService.show(
          1001,
          'Bạn có ổn không?',
          emergency
              ? 'Nghi có va chạm hoặc ngã. Mở ứng dụng để xác nhận.'
              : 'Kiểm tra an toàn. Không tự động gửi SOS.',
        ),
      );
      _events.add(SafetyEvent(SafetyEventType.crash, crash: event));
    }
    notifyListeners();
  }

  void _onPosition(Position position) {
    final now = DateTime.now();
    if (usableCrashLocation(position, now) &&
        (_lastReliablePosition == null ||
            position.timestamp.isAfter(_lastReliablePosition!.timestamp))) {
      _lastReliablePosition = position;
    }
    final speed = simulatedSpeedKmh ?? math.max(0, position.speed * 3.6);
    if (_monitoring &&
        simulatedSpeedKmh == null &&
        !position.timestamp.isAfter(now)) {
      crashDetector.addSpeed(mountedSpeed(position), position.timestamp);
    }
    final point = LatLng(position.latitude, position.longitude);
    _accumulate(point, speed.toDouble(), now);
    final visited = guidance.visited;
    final prompt = guidance.update(position, speed.toDouble());
    if (prompt != null && !incident.active) _speak(prompt);
    if (guidance.visited != visited) {
      final id = activeTripId;
      final count = guidance.visited;
      unawaited(
        SharedPreferences.getInstance().then((prefs) {
          if (id == activeTripId) prefs.setInt('visited_$id', count);
        }),
      );
    }
    if (guidance.shouldReroute(now) && guidance._time == position.timestamp) {
      unawaited(_reroute(guidance, point, now));
    }
    if (position.accuracy <= 40 && guidance._time == position.timestamp) {
      _checkRouteDeviation(point, position.timestamp);
    }
    notifyListeners();
  }

  void _checkRouteDeviation(LatLng point, DateTime sampleAt) {
    final routePoints = guidance.points;
    if (!isTracking || routePoints.length < 2) return;
    final distance = distanceFromRouteMeters(point, routePoints);
    final changed = _routeDeviationMonitor.update(distance, sampleAt);
    if (changed == null) return;

    _offRouteAlertPending = changed;
    if (changed) {
      log('route deviation sustained at ${distance.round()} m');
      unawaited(
        NotificationService.show(
          1005,
          'Đang lệch lộ trình',
          'Bạn đang cách tuyến dự kiến ${distance.round()} m. Hãy kiểm tra bản đồ.',
        ),
      );
    } else {
      log('route deviation cleared');
      unawaited(
        NotificationService.show(
          1005,
          'Đã trở lại lộ trình',
          'Cảnh báo lệch tuyến đã được đóng.',
        ),
      );
      if (routeAlerts.type == 'offroute') {
        unawaited(_resolveOffRouteAlert());
      }
    }
    _events.add(SafetyEvent(SafetyEventType.offRoute, isOffRoute: changed));
    if (changed) unawaited(_ensureOffRouteAlert());
  }

  Future<void> _resolveOffRouteAlert() async {
    try {
      await routeAlerts.resolve();
    } on Object catch (exception) {
      log('off-route alert resolution failed: $exception');
    }
  }

  Future<void> _ensureOffRouteAlert() async {
    final id = activeTripId;
    if (!_routeDeviationMonitor.isOffRoute ||
        !_offRouteAlertPending ||
        id == null ||
        routeAlerts.active) {
      return;
    }
    try {
      await routeAlerts.raise(id, 'offroute');
      if (routeAlerts.active && routeAlerts.type == 'offroute') {
        _offRouteAlertPending = false;
      }
    } on Object catch (exception) {
      log('off-route alert failed: $exception');
    }
  }

  Future<void> _checkLowBatteryAlert() async {
    final id = activeTripId;
    if (!isTracking || id == null || _batteryAlertCheckInProgress) return;
    _batteryAlertCheckInProgress = true;
    try {
      final battery = await _tracker?.readBattery();
      if (!isTracking || activeTripId != id || !isLowBatteryLevel(battery)) {
        return;
      }
      final prefs = await SharedPreferences.getInstance();
      final key = 'low_battery_alerted_$id';
      if (prefs.getBool(key) == true) return;

      if (activeTripId != id || batteryAlerts.active) return;
      unawaited(
        NotificationService.show(
          1006,
          'Pin yếu · $battery%',
          'Hãy sạc pin để tiếp tục chia sẻ vị trí.',
        ),
      );
      _events.add(const SafetyEvent(SafetyEventType.lowBattery));
      await batteryAlerts.raise(id, 'lowBattery');
      if (batteryAlerts.tripId == id) await prefs.setBool(key, true);
    } on Object catch (exception) {
      log('low-battery check failed: $exception');
    } finally {
      _batteryAlertCheckInProgress = false;
    }
  }

  void _accumulate(LatLng point, double speedKmh, DateTime now) {
    final last = _lastPoint;
    final lastAt = _lastSampleAt;
    if (lastAt != null) {
      // Sub-second jitter must not discard a whole second on each fix.
      _elapsedMillis += now.difference(lastAt).inMilliseconds.clamp(0, 30000);
      final seconds = _elapsedMillis ~/ 1000;
      _elapsedMillis %= 1000;
      if (speedKmh >= idleDetector.idleSpeedKmh) {
        movingSeconds += seconds;
      } else {
        restSeconds += seconds;
      }
    }
    final delta = last == null ? 0 : metersBetween(last, point);
    // Accumulate short moving samples until they clear the jitter threshold.
    if (delta > 3 && speedKmh >= idleDetector.idleSpeedKmh) {
      distanceMeters += delta;
    }
    if (last == null || delta > 3) traveled.add(point);
    if (last == null || delta > 3 || speedKmh < idleDetector.idleSpeedKmh) {
      _lastPoint = point;
    }
    _lastSampleAt = now;
    currentSpeedKmh = speedKmh;
    if (speedKmh > maxSpeedKmh) maxSpeedKmh = speedKmh;

    idleDetector.update(speedKmh, now, point: point);
    unawaited(_persistStats());
  }

  void _tick() {
    final now = DateTime.now();
    // A silent location stream would otherwise stop refreshing sensor health.
    if (_monitorStarted != null &&
        (_lastSampleAt == null ||
            now.difference(_lastSampleAt!).inSeconds >= 4)) {
      notifyListeners();
    }
    unawaited(_checkLowBatteryAlert());
    if (_offRouteAlertPending) unawaited(_ensureOffRouteAlert());
    if (simulatedSpeedKmh != null) {
      crashDetector.addSpeed(simulatedSpeedKmh!, now);
      idleDetector.update(simulatedSpeedKmh!, now);
    }
    final rest = idleDetector.restUntil;
    if (rest != null && !now.isBefore(rest)) {
      idleDetector.endRest(now);
      unawaited(SafetyAlarm.pulse());
      unawaited(
        NotificationService.show(
          1003,
          'Hết giờ nghỉ chân',
          'Sẵn sàng tiếp tục hành trình chưa?',
        ),
      );
      _events.add(const SafetyEvent(SafetyEventType.restEnded));
      notifyListeners();
    }
    if (!alerts.active &&
        !incident.active &&
        !_idlePromptOpen &&
        idleDetector.check(now)) {
      _idlePromptOpen = true;
      unawaited(SafetyAlarm.pulse());
      final stopped = idleDetector.stoppedFor(now);
      unawaited(
        NotificationService.show(
          1002,
          'Bạn đã dừng ${stopped.inMinutes} phút, mọi thứ ổn chứ?',
          'Không phản hồi trong 3 phút, RoadMate sẽ báo người thân.',
        ),
      );
      log('idle ${stopped.inMinutes} min → ask rider');
      _events.add(SafetyEvent(SafetyEventType.idle, stoppedFor: stopped));
    }
  }

  // ---------- Navigation progress

  double? get remainingMinutes {
    final remaining = guidance.remaining;
    if (remaining == null || guidance.offRoute) return null;
    final minutes = guidance.durationMinutes;
    if (minutes != null && minutes > 0) {
      return minutes * (1 - guidance.fraction);
    }
    return remaining / 1000 / math.max(averageSpeedKmh, 30) * 60;
  }

  DateTime? get eta {
    final minutes = remainingMinutes;
    return minutes == null
        ? null
        : DateTime.now().add(Duration(minutes: minutes.round()));
  }

  void _speak(String text) {
    if (!voiceEnabled) return;
    unawaited(_tts.speak(text).catchError((Object _) => null));
  }

  // ---------- Stats persistence (survives app restarts mid-trip)

  Future<void> _persistStats() async {
    final id = activeTripId;
    if (id == null) return;
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString(
      'trip_stats_$id',
      jsonEncode({
        'distance': distanceMeters,
        'moving': movingSeconds,
        'rest': restSeconds,
        'max': maxSpeedKmh,
      }),
    );
  }

  void _restoreStats(SharedPreferences prefs, String tripId) {
    distanceMeters = 0;
    movingSeconds = 0;
    restSeconds = 0;
    maxSpeedKmh = 0;
    traveled.clear();
    guidance = RideGuidance();
    _elapsedMillis = 0;
    currentSpeedKmh = 0;
    _lastPoint = null;
    _lastSampleAt = null;
    startedAt = null;
    final saved = prefs.getString('trip_stats_$tripId');
    if (saved == null) return;
    final json = Map<String, dynamic>.from(jsonDecode(saved) as Map);
    distanceMeters = asDouble(json['distance']) ?? 0;
    movingSeconds = (json['moving'] as num?)?.toInt() ?? 0;
    restSeconds = (json['rest'] as num?)?.toInt() ?? 0;
    maxSpeedKmh = asDouble(json['max']) ?? 0;
  }

  Future<void> finishRide(String id) async {
    final tracker = _tracker;
    if (tracker == null || activeTripId != id) {
      throw StateError('Chuyến đi đã thay đổi.');
    }
    await tracker.finish();
    await stopTracking();
    await clearFinishedTripAlert(id);
    markDataChanged();
  }

  Future<void> stopTracking() async {
    final id = activeTripId;
    await _tracker?.stop();
    _tracker = null;
    _stopSafetyMonitoring();
    await incident.dismiss();
    try {
      await _tts.stop();
    } on Object {
      /* Speech may be unavailable. */
    }
    activeTripId = null;
    _clearGroup();
    trip = null;
    guidance = RideGuidance();
    _routeDeviationMonitor.reset();
    _offRouteAlertPending = false;
    idleDetector.restUntil = null;
    final prefs = await SharedPreferences.getInstance();
    await prefs.remove('active_trip_id');
    if (id != null) {
      await prefs.remove('crash_group_$id');
      await prefs.remove('trip_stats_$id');
      await prefs.remove('trip_steps_$id');
      await prefs.remove('visited_$id');
      await prefs.remove('active_trip_$id');
    }
    notifyListeners();
  }

  Future<void> clearFinishedTripAlert(String finishedTripId) async {
    await Future.wait([
      for (final controller in [alerts, routeAlerts, batteryAlerts])
        controller.clearAfterTripFinished(finishedTripId),
    ]);
    final prefs = await SharedPreferences.getInstance();
    await prefs.remove('low_battery_alerted_$finishedTripId');
  }

  // ---------- Rider actions

  Future<Position?> _currentPosition() async {
    final latest = latestPosition;
    if (latest != null &&
        DateTime.now().difference(latest.timestamp) <
            const Duration(seconds: 30)) {
      return latest;
    }
    try {
      return await Geolocator.getCurrentPosition(
        locationSettings: const LocationSettings(
          accuracy: LocationAccuracy.high,
          timeLimit: Duration(seconds: 8),
        ),
      );
    } on Object {
      return latest ??
          (kIsWeb ? null : await Geolocator.getLastKnownPosition());
    }
  }

  /// Sends an emergency alert of [type] (crash | idle | sos) to contacts.
  Future<void> raiseAlert(String type) async {
    final id = activeTripId;
    if (id == null) throw Exception('Hãy bắt đầu một chuyến đi trước.');
    if (type == 'idle' && incident.active) return;
    if (type == 'sos') await incident.dismiss();
    if (type == 'sos' || type == 'crash' || type == 'idle') {
      _idlePromptOpen = false;
    }
    final controller = switch (type) {
      'lowBattery' => batteryAlerts,
      'offroute' => routeAlerts,
      _ => alerts,
    };
    await controller.raise(id, type);
  }

  /// "Tôi ổn" on the crash countdown: false alarm, nothing is sent.
  Future<void> dismissCrash() async {
    await incident.dismiss();
    log('user: "Tôi ổn" → false alarm logged');
    notifyListeners();
  }

  /// "Tôi ổn, đi tiếp" on the idle prompt.
  Future<void> acknowledgeIdle() async {
    _idlePromptOpen = false;
    idleDetector.acknowledge(DateTime.now());
    await SafetyAlarm.stop();
    log('user: idle ok');
    notifyListeners();
  }

  Future<void> startRest(int minutes) async {
    _idlePromptOpen = false;
    await SafetyAlarm.stop();
    crashDetector.enabled = false;
    idleDetector.startRest(DateTime.now(), Duration(minutes: minutes));
    log('rest $minutes min');
    notifyListeners();
    final id = activeTripId;
    if (id != null) {
      unawaited(
        api.setRest(id, minutes.clamp(5, 480)).catchError((Object error) {
          log('rest sync failed: $error');
        }),
      );
    }
  }

  Future<void> extendRest(int minutes) async {
    final now = DateTime.now();
    final until = idleDetector.restUntil;
    final base = until != null && until.isAfter(now) ? until : now;
    final total = base.add(Duration(minutes: minutes)).difference(now);
    await startRest(total.inMinutes + 1);
  }

  Future<void> endRest() async {
    idleDetector.endRest(DateTime.now());
    log('rest ended');
    notifyListeners();
    final id = activeTripId;
    if (id != null) {
      unawaited(
        api.clearRest(id).catchError((Object error) {
          log('clear rest failed: $error');
        }),
      );
    }
  }

  // ---------- Debug Simulator

  void setSimulatedSpeed(double? kmh) {
    crashDetector.trace.recording = false;
    crashDetector.reset();
    simulatedSpeedKmh = kmh;
    if (kmh != null) {
      final now = DateTime.now();
      crashDetector.addSpeed(kmh, now);
      idleDetector.update(kmh, now);
      currentSpeedKmh = kmh;
    }
    notifyListeners();
  }

  /// Runs an isolated detector with a synthetic 4.5g impact at
  /// 46 km/h followed by 5 seconds of stillness at 1 km/h.
  void simulateCrash() {
    final start = DateTime.now();
    final crashDetector = CrashDetector(
      thresholdG: this.crashDetector.thresholdG,
    );
    crashDetector.addSpeed(46, start.subtract(const Duration(seconds: 2)));
    crashDetector.addAcceleration(25, 30, 20, start);
    crashDetector.addAcceleration(
      25,
      30,
      20,
      start.add(const Duration(milliseconds: 20)),
    );
    crashDetector.addSpeed(1, start.add(const Duration(seconds: 1)));
    crashDetector.addSpeed(0, start.add(const Duration(seconds: 4)));
    CrashEvent? event;
    for (var ms = 100; ms <= 5200 && event == null; ms += 100) {
      event = crashDetector.addAcceleration(
        0.05,
        0.1,
        9.8,
        start.add(Duration(milliseconds: ms)),
      );
    }
    final id = activeTripId;
    if (event != null && id != null && _monitoring) {
      unawaited(incident.begin(id, event, simulate: true));
    }
  }

  void simulateIdle() {
    idleDetector.update(0, DateTime.now(), point: latestPoint);
    idleDetector.simulateElapsed(DateTime.now());
    _idlePromptOpen = false;
    log('simulate idle ${idleDetector.threshold().inMinutes} min');
    _tick();
  }

  void simulateOffline(Duration duration) {
    final tracker = _tracker;
    if (tracker == null) return;
    tracker.offlineUntil = DateTime.now().add(duration);
    log('simulate offline ${duration.inMinutes} min (points stay local)');
    notifyListeners();
  }

  void clearSimulatedOffline() {
    _tracker?.offlineUntil = null;
    log('network back → sync ${_tracker?.pendingCount ?? 0} points');
    unawaited(_tracker?.flush());
    notifyListeners();
  }

  @override
  void dispose() {
    activeTripId = null;
    _clearGroup();
    guidance = RideGuidance();
    WidgetsBinding.instance.removeObserver(this);
    incident.dispose();
    _stopSafetyMonitoring();
    final tracker = _tracker;
    _tracker = null;
    unawaited(tracker?.stop());
    unawaited(_events.close());
    for (final controller in [alerts, routeAlerts, batteryAlerts]) {
      controller
        ..removeListener(notifyListeners)
        ..dispose();
    }
    super.dispose();
  }
}

/// For collision analysis, missing speed is unknown, never a measured stop.
double? mountedSpeed(Position fix) {
  if (!fix.hasSpeed ||
      fix.isMocked ||
      !fix.speed.isFinite ||
      fix.speed < 0 ||
      !fix.accuracy.isFinite ||
      fix.accuracy < 0 ||
      fix.accuracy > 40 ||
      (fix.hasSpeedAccuracy &&
          (!fix.speedAccuracy.isFinite ||
              fix.speedAccuracy < 0 ||
              fix.speedAccuracy > 2))) {
    return null;
  }
  return fix.speed * 3.6;
}
