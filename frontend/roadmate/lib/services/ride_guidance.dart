part of '../main.dart';

/// Signed clockwise turn, including the short way across north.
double headingDelta(double from, double to) => (to - from + 540) % 360 - 180;

double _bearing(LatLng a, LatLng b) =>
    (math.atan2(
              (b.longitude - a.longitude) *
                  math.cos(a.latitude * math.pi / 180),
              b.latitude - a.latitude,
            ) *
            180 /
            math.pi +
        360) %
    360;

LatLng _between(LatLng a, LatLng b, double t) => LatLng(
  a.latitude + (b.latitude - a.latitude) * t,
  a.longitude + (b.longitude - a.longitude) * t,
);

LatLng _coordinate(Map data) =>
    LatLng(asDouble(data['lat'])!, asDouble(data['lng'])!);

typedef _Match = ({
  LatLng point,
  int segment,
  double along,
  double gap,
  double course,
});

/// Display and directions only. Recorded fixes and safety inputs stay raw.
class RideGuidance {
  RideGuidance({this.stops = const []});

  final List<LatLng> stops;
  int visited = 0;
  List<LatLng> get pendingStops => stops.skip(visited).toList();
  List<LatLng> points = const [];
  final List<double> _distances = [];
  List<Map<String, dynamic>> _steps = const [];
  final List<double> _turns = [];
  int _next = 0;
  int _spokenStage = 0;
  _Match? _match;
  LatLng? _anchor;
  DateTime? _time;
  LatLng? rider;
  double? heading;
  double accuracy = 0;
  double zoom = 17.3;
  int _speedBand = 0;
  int _misses = 0;
  DateTime? _missedSince;
  DateTime? _attempt;
  bool rerouting = false;
  String? warning;
  double? durationMinutes;

  bool get offRoute => _misses >= 3;
  double get progress => _match?.along ?? 0;
  double? get remaining =>
      _distances.isEmpty ? null : _distances.last - progress;
  double get fraction => _distances.isEmpty || _distances.last == 0
      ? 0
      : progress / _distances.last;
  List<LatLng> get ahead => _match == null
      ? points
      : [_match!.point, ...points.skip(_match!.segment + 1)];
  List<LatLng> get behind => _match == null
      ? const []
      : [...points.take(_match!.segment + 1), _match!.point];

  Map<String, dynamic>? get next =>
      offRoute || _next >= _steps.length ? null : _steps[_next];
  double? get turnDistance =>
      next == null ? null : math.max(0, _turns[_next] - progress);
  Map<String, dynamic>? get following =>
      next != null &&
          _next + 1 < _steps.length &&
          _turns[_next + 1] - _turns[_next] <= 120 &&
          turnDistance! < 300
      ? _steps[_next + 1]
      : null;
  LatLng? get turnPoint {
    final step = next;
    if (step == null || step['lat'] == null || step['lng'] == null) return null;
    return _coordinate(step);
  }

  void setRoute(List<LatLng> route, {double? minutes}) {
    points = route;
    durationMinutes = minutes;
    _distances.clear();
    for (var i = 0; i < route.length; i++) {
      _distances.add(
        i == 0 ? 0 : _distances.last + metersBetween(route[i - 1], route[i]),
      );
    }
    _match = null;
    _misses = 0;
    _missedSince = null;
    warning = null;
    setSteps(const []);
    if (_anchor != null) _locate(_anchor!, false);
  }

  // Each instruction belongs to the START of a step. Use its distance as
  // a hint to distinguish repeated crossings of the same junction.
  void setSteps(List<Map<String, dynamic>> steps) {
    _steps = steps;
    _turns.clear();
    _next = 0;
    _spokenStage = 0;
    var expected = 0.0;
    for (final step in steps) {
      final previous = _turns.lastOrNull ?? 0;
      final location = step['lat'] == null || step['lng'] == null
          ? null
          : _project(
              _coordinate(step),
              from: math.max(previous, expected - 200),
              to: expected + 200,
            );
      final distance = location != null && location.gap < 60
          ? location.along
          : expected;
      _turns.add(math.max(previous, distance));
      expected = _turns.last + (asDouble(step['distanceM']) ?? 0);
    }
    // The first instruction describes departure, not an upcoming turn.
    if (steps.isNotEmpty && _turns.first <= 10) _next++;
    _advance();
  }

  _Match? _project(
    LatLng point, {
    double from = 0,
    double to = double.infinity,
    double? direction,
  }) {
    final scale = math.cos(point.latitude * math.pi / 180);
    _Match? best;
    var score = double.infinity;
    var low = 0;
    var high = points.length - 1;
    while (low < high) {
      final mid = (low + high) ~/ 2;
      if (_distances[mid + 1] < from) {
        low = mid + 1;
      } else {
        high = mid;
      }
    }
    for (var i = low; i + 1 < points.length && _distances[i] <= to; i++) {
      final a = points[i], b = points[i + 1];
      final dx = (b.longitude - a.longitude) * scale;
      final dy = b.latitude - a.latitude;
      final length2 = dx * dx + dy * dy;
      if (length2 == 0) continue;
      final t =
          (((point.longitude - a.longitude) * scale * dx +
                      (point.latitude - a.latitude) * dy) /
                  length2)
              .clamp(0.0, 1.0);
      final projected = _between(a, b, t);
      final along = _distances[i] + t * (_distances[i + 1] - _distances[i]);
      if (along < from || along > to) continue;
      final gap = metersBetween(point, projected);
      final course = _bearing(a, b);
      final cost =
          gap +
          (direction == null ? 0 : headingDelta(direction, course).abs() / 10);
      if (cost < score) {
        score = cost;
        best = (
          point: projected,
          segment: i,
          along: along,
          gap: gap,
          course: course,
        );
      }
    }
    return best;
  }

  void _locate(LatLng point, bool moving, {bool reacquire = false}) {
    rider = point;
    if (accuracy > 40) return;
    if (visited < stops.length && metersBetween(point, stops[visited]) <= 35) {
      visited++;
    }
    if (points.length < 2) return;
    final direction = moving ? heading : null;
    final hit = _project(
      point,
      from: math.max(0, progress - 35),
      to: _match == null || reacquire || offRoute
          ? double.infinity
          : progress + 300,
      direction: direction,
    );
    final opposite =
        hit != null &&
        direction != null &&
        headingDelta(direction, hit.course).abs() > 115;
    if (hit == null || hit.gap > math.max(35, accuracy * 1.6) || opposite) {
      if (moving) {
        _missedSince ??= _time;
        _misses++;
      }
      return;
    }
    _missedSince = null;
    _misses = 0;
    if (hit.gap <= (accuracy * 1.4).clamp(12, 26)) rider = hit.point;
    if (hit.along >= progress) _match = hit;
    _advance();
  }

  void _advance() {
    while (_next < _turns.length && progress > _turns[_next] + 6) {
      _next++;
      _spokenStage = 0;
    }
  }

  /// Returns at most one voice prompt for this fix.
  String? update(Position fix, double speed) {
    if (_time != null && !fix.timestamp.isAfter(_time!)) return null;
    final previous = _anchor;
    final gap = _time == null ? null : fix.timestamp.difference(_time!);
    _time = fix.timestamp;
    final point = LatLng(fix.latitude, fix.longitude);
    accuracy = fix.accuracy;
    if (accuracy > 40) {
      rider ??= point;
      return null;
    }
    final moved = previous == null ? 0.0 : metersBetween(previous, point);
    final moving =
        speed > 3 || (!fix.hasSpeed && moved > math.max(6, accuracy));
    if (!moving && moved < math.max(8, accuracy) && previous != null) {
      return null;
    }
    if (moving) {
      final valid =
          (fix.hasHeading || fix.heading > 0) &&
          fix.heading >= 0 &&
          fix.heading < 360 &&
          fix.headingAccuracy >= 0 &&
          fix.headingAccuracy <= 45;
      final course = valid
          ? fix.heading
          : previous != null && moved >= 4
          ? _bearing(previous, point)
          : null;
      if (course != null) {
        final delta = headingDelta(heading ?? course, course);
        heading = heading == null || gap!.inSeconds > 5
            ? course
            : (heading! + delta * (delta.abs() > 35 ? .85 : .48)) % 360;
      }
    }
    _anchor = point;
    _locate(point, moving, reacquire: gap != null && gap.inSeconds > 10);
    final distance = turnDistance;
    // Hysteresis around 30 and 60 km/h prevents zoom hunting. Fractional
    // zoom enlarges the street labels baked into the raster tiles.
    if (speed >= 64) {
      _speedBand = 2;
    } else if (speed <= 26) {
      _speedBand = 0;
    } else if ((_speedBand == 2 && speed <= 56) ||
        (_speedBand == 0 && speed >= 34)) {
      _speedBand = 1;
    }
    zoom = distance != null && distance <= 150
        ? (following == null ? 18.2 : 18.45)
        : 17.3 - _speedBand;
    if (!moving || distance == null || _misses > 0) return null;
    final instruction = next!['instruction']?.toString() ?? '';
    if (instruction.isEmpty) return null;
    final stage = distance <= (speed / 3.6 * 1.5).clamp(12, 32)
        ? 3
        : distance <= (speed / 3.6 * 8).clamp(65, 175)
        ? 2
        : distance <= (speed / 3.6 * 36).clamp(200, 600)
        ? 1
        : 0;
    if (stage <= _spokenStage) return null;
    _spokenStage = stage;
    return stage == 3
        ? instruction
        : 'Sau ${formatDistance(distance)}, $instruction';
  }

  bool shouldReroute(DateTime now) =>
      offRoute &&
      !rerouting &&
      accuracy <= 40 &&
      now.difference(_missedSince!).inSeconds >= 3 &&
      (_attempt == null || now.difference(_attempt!).inSeconds >= 30);

  Future<bool> reroute(
    DateTime now,
    Future<Map<String, dynamic>> Function() request,
  ) async {
    if (!shouldReroute(now)) return false;
    rerouting = true;
    _attempt = now;
    final count = visited;
    final since = _missedSince;
    try {
      final result = await request().timeout(const Duration(seconds: 15));
      if (!offRoute || _missedSince != since || count != visited) return false;
      final route = decodePolyline(result['polyline'] as String?);
      if (route.length < 2) return false;
      final steps = (result['steps'] as List? ?? [])
          .cast<Map<String, dynamic>>()
          .toList();
      setRoute(route, minutes: asDouble(result['etaMinutes']));
      setSteps(steps);
      final warnings = result['warnings'] as List?;
      warning = warnings?.firstOrNull?['message']?.toString();
      return true;
    } finally {
      rerouting = false;
    }
  }
}
