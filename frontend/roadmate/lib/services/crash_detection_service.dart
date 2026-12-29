import 'dart:collection';
import 'dart:convert';
import 'dart:math' as math;

part 'crash_trace.dart';

/// Impact threshold (g) for each backend `crashSensitivity` value.
double crashThresholdG(String? sensitivity) => switch (sensitivity) {
  'high' => 3.0,
  'low' => 4.0,
  _ => 3.5,
};

String crashSensitivityLabel(String? sensitivity) => switch (sensitivity) {
  'high' => 'Nhạy (3g)',
  'low' => 'Ít (4g)',
  _ => 'Trung bình (3.5g)',
};

enum CrashRisk { check, emergency }

enum CrashKind { impact, fall }

enum SpeedReliability { reliable, uncertain, stale, unavailable }

class CrashEvent {
  const CrashEvent({
    required this.peakG,
    required this.speedBeforeKmh,
    required this.at,
    required this.risk,
    required this.kind,
    required this.score,
    required this.evidence,
  });
  final double peakG;
  final double? speedBeforeKmh;
  final DateTime at;
  final CrashRisk risk;
  final CrashKind kind;
  // Rule points, not a probability.
  final int score;
  final Map<String, num> evidence;

  Map<String, dynamic> toJson() => {
    'peak': peakG,
    'before': speedBeforeKmh,
    'at': at.toUtc().toIso8601String(),
    'risk': risk.name,
    'kind': kind.name,
    'score': score,
    'evidence': evidence,
  };
  factory CrashEvent.fromJson(Map<String, dynamic> json) => CrashEvent(
    peakG: (json['peak'] as num).toDouble(),
    speedBeforeKmh: (json['before'] as num?)?.toDouble(),
    at: DateTime.parse(json['at']),
    risk: CrashRisk.values.byName(json['risk']),
    kind: CrashKind.values.byName(json['kind']),
    score: json['score'],
    evidence: Map<String, num>.from(json['evidence']),
  );
}

class _Vector {
  const _Vector(this.x, this.y, this.z);
  final double x, y, z;
  double get length => math.sqrt(x * x + y * y + z * z);
  _Vector scale(double f) => _Vector(x * f, y * f, z * f);
  _Vector operator +(_Vector b) => _Vector(x + b.x, y + b.y, z + b.z);
  _Vector cross(_Vector b) =>
      _Vector(y * b.z - z * b.y, z * b.x - x * b.z, x * b.y - y * b.x);
  _Vector get unit => scale(1 / length);
  double degreesTo(_Vector b) =>
      math.acos(
        ((x * b.x + y * b.y + z * b.z) / (length * b.length)).clamp(-1, 1),
      ) *
      180 /
      math.pi;
}

typedef _Fix = ({DateTime at, double? speed});
typedef _Motion = ({
  DateTime at,
  _Vector acceleration,
  _Vector? gravity,
  double rotation,
});

class _Candidate {
  _Candidate(this.start, this.before, this.reference);
  final DateTime start;
  final _Fix? before;
  final _Vector? reference;
  double peak = 0, spin = 0, tilt = 0, deceleration = 0;
  int impacts = 0, impactSamples = 0;
  DateTime? lastPeak, lastCheck;
  bool above = false;
}

/// A fixed mount lets us compare the gravity direction before and after a
/// disturbance without assuming portrait orientation or a specific bracket.
class CrashDetector {
  CrashDetector({this.thresholdG = 3.5, this.onLog});
  double thresholdG;
  final void Function(String)? onLog;
  // This is a scoring bonus. Slow falls are still eligible.
  final double minSpeedBeforeKmh = 15;
  static const _history = Duration(seconds: 10);
  static const _maxAge = Duration(seconds: 4);
  static const _gap = Duration(milliseconds: 250);
  static const _settle = Duration(milliseconds: 1500);
  final _fixes = Queue<_Fix>();
  final _motion = Queue<_Motion>();
  final trace = CrashTrace();
  _Vector? _gravity;
  _Candidate? _candidate;
  DateTime? _gyroAt;
  double _rotation = 0;
  bool _enabled = true;
  bool get enabled => _enabled;
  set enabled(bool value) {
    if (value != _enabled) reset();
    _enabled = value;
  }

  bool get isEvaluating => _candidate != null;
  static double magnitudeG(double x, double y, double z) =>
      _Vector(x, y, z).length / 9.81;
  void reset() {
    _candidate = null;
    _gravity = null;
    _gyroAt = null;
    _rotation = 0;
    _motion.clear();
    _fixes.clear();
    trace.clear();
  }

  void addSpeed(double? kmh, DateTime at) {
    if (!enabled || (_fixes.isNotEmpty && !at.isAfter(_fixes.last.at))) return;
    final value = kmh != null && kmh.isFinite && kmh >= 0 ? kmh : null;
    _fixes.add((at: at, speed: value));
    while (at.difference(_fixes.first.at) > _history || _fixes.length > 256) {
      _fixes.removeFirst();
    }
    trace._add(at, 's', value);
  }

  _Fix? _latest(DateTime at) =>
      _fixes.lastWhereOrNull((f) => !f.at.isAfter(at));
  SpeedReliability reliability(DateTime at) {
    final fix = _latest(at);
    if (fix == null) return SpeedReliability.unavailable;
    if (at.difference(fix.at) > _maxAge) return SpeedReliability.stale;
    return fix.speed == null
        ? SpeedReliability.uncertain
        : SpeedReliability.reliable;
  }

  void addGyroscope(double x, double y, double z, DateTime at) {
    final rate = _Vector(x, y, z);
    final prev = _gyroAt;
    if (!enabled ||
        !rate.length.isFinite ||
        (prev != null && !at.isAfter(prev))) {
      return;
    }
    _gyroAt = at;
    _rotation = rate.length;
    trace._add(at, 'g', x, y, z);
    final gravity = _gravity;
    if (prev == null || gravity == null) return;
    final dt = at.difference(prev).inMicroseconds / 1e6;
    if (dt <= 0.1) {
      // Propagate gravity in the rotating device frame. Accelerometer
      // corrections below constrain drift only close to one g.
      _gravity = (gravity + gravity.cross(rate).scale(dt)).unit;
    }
  }

  CrashEvent? addAcceleration(double x, double y, double z, DateTime at) {
    final a = _Vector(x, y, z).scale(1 / 9.81);
    final g = a.length;
    if (!enabled || !g.isFinite) return null;
    final prev = _motion.lastOrNull?.at;
    if (prev != null && !at.isAfter(prev)) return null;
    if (prev != null && at.difference(prev) > _gap) {
      _candidate = null;
      _motion.clear();
      _gravity = null;
    }
    trace._add(at, 'a', x, y, z);
    final dt = prev == null ? 0.0 : at.difference(prev).inMicroseconds / 1e6;
    if ((g - 1).abs() < 0.18) {
      final alpha = 1 - math.exp(-dt / 0.45);
      _gravity = _gravity == null
          ? a.unit
          : (_gravity!.scale(1 - alpha) + a.unit.scale(alpha)).unit;
    }
    final gyroAge = _gyroAt == null ? null : at.difference(_gyroAt!);
    final spin =
        gyroAge != null &&
            !gyroAge.isNegative &&
            gyroAge <= const Duration(milliseconds: 120)
        ? _rotation
        : 0.0;
    _motion.add((at: at, acceleration: a, gravity: _gravity, rotation: spin));
    while (at.difference(_motion.first.at) > _history ||
        _motion.length > 2000) {
      _motion.removeFirst();
    }

    var c = _candidate;
    if (c == null) {
      if (g < thresholdG * 0.78 && spin < 2.2) return null;
      final latest = _latest(at);
      final before = reliability(at) == SpeedReliability.reliable
          ? latest
          : null;
      // A measured stop supersedes any old maximum speed.
      if (before != null && before.speed! < 3) return null;
      final ref = _motion
          .lastWhereOrNull(
            (m) => at.difference(m.at) >= const Duration(milliseconds: 700),
          )
          ?.gravity;
      if (before == null && ref == null) return null;
      c = _candidate = _Candidate(at, before, ref);
      onLog?.call(
        'candidate at ${g.toStringAsFixed(2)}g, GPS ${reliability(at).name}',
      );
    }
    c.peak = math.max(c.peak, g);
    c.spin = math.max(c.spin, spin);
    final above = g >= thresholdG * 0.78;
    if (above) c.impactSamples++;
    if (above &&
        !c.above &&
        (c.lastPeak == null ||
            at.difference(c.lastPeak!).inMilliseconds >= 160)) {
      c.impacts++;
      c.lastPeak = at;
    }
    c.above = above;
    final elapsed = at.difference(c.start).inMilliseconds;
    if (elapsed < 2500 ||
        (elapsed < 15000 &&
            c.lastCheck != null &&
            at.difference(c.lastCheck!).inMilliseconds < 100)) {
      return null;
    }
    c.lastCheck = at;
    return _evaluate(c, at, elapsed);
  }

  CrashEvent? _evaluate(_Candidate c, DateTime at, int elapsed) {
    final recent = _motion
        .where((m) => at.difference(m.at) <= _settle)
        .toList();
    if (recent.length < 12 ||
        at.difference(recent.first.at).inMilliseconds < 1300) {
      if (elapsed >= 15000) _candidate = null;
      return null;
    }
    final mean = recent
        .fold(const _Vector(0, 0, 0), (sum, m) => sum + m.acceleration)
        .scale(1 / recent.length);
    // Vector dispersion catches a phone moving at constant |a|, including
    // rotations which the variance of magnitude alone cannot distinguish.
    final noise =
        recent.fold<double>(0, (v, m) {
          final residual = (m.acceleration + mean.scale(-1)).length;
          return v + residual * residual;
        }) /
        recent.length;
    final still =
        (mean.length - 1).abs() < 0.15 &&
        noise < 0.035 &&
        recent.every((m) => m.rotation < 0.65);
    if (!still) {
      if (elapsed >= 15000) _candidate = null;
      return null;
    }
    c.tilt = c.reference?.degreesTo(mean) ?? 0;
    final fall = c.tilt >= 55 && c.spin >= 2.2;
    final strong = c.peak >= thresholdG;
    final moderate = c.peak >= thresholdG * 0.78;
    final before = c.before?.speed;
    final fix = _latest(at);
    final after =
        fix != null &&
            fix.at.isAfter(c.start) &&
            reliability(at) == SpeedReliability.reliable
        ? fix.speed
        : null;
    final stopped = after != null && after < 3;
    final riding = before != null && before > minSpeedBeforeKmh;
    final post = _fixes.where(
      (f) => f.at.isAfter(c.start) && !f.at.isAfter(at) && f.speed != null,
    );
    if (before != null) {
      for (final f in post) {
        final dt = f.at.difference(c.before!.at).inMilliseconds / 1000;
        if (dt >= 0.3 && dt <= 4) {
          c.deceleration = math.max(
            c.deceleration,
            (before - f.speed!) / 3.6 / dt,
          );
        }
      }
    }
    final abrupt = c.deceleration >= 3;
    final multiple = c.impacts >= 2;
    final turning = c.spin >= 2.2;
    final continued =
        after != null && after >= 3 && before != null && after >= before * 0.85;
    if (continued && elapsed >= 5000 && !fall) {
      _candidate = null;
      return null;
    }
    // Evaluate fast for corroborated falls, but allow a sliding bike to
    // settle and delayed GPS fixes to arrive for up to 15 seconds.
    final score =
        (strong
            ? 30
            : moderate
            ? 15
            : 0) +
        (turning ? 15 : 0) +
        (c.tilt >= 55 ? 25 : 0) +
        (multiple ? 10 : 0) +
        (stopped ? 15 : 0) +
        (abrupt ? 15 : 0) +
        (riding ? 5 : 0) +
        10;
    // A stopped phone and an isolated spike can also be a loose mount.
    // Require independently measured motion and corroborating observations.
    // Two consecutive, separated fixes prevent duplicates and a single
    // zero-speed outlier from confirming a collision.
    final previous = fix == null
        ? null
        : post.lastWhereOrNull((f) => f.at.isBefore(fix.at));
    final confirmedStop =
        stopped &&
        previous != null &&
        previous.speed! < 3 &&
        at.difference(previous.at) <= _maxAge &&
        fix!.at.difference(previous.at).inMilliseconds >= 300;
    final supportedFall = fall && before != null && (moderate || confirmedStop);
    final supportedImpact =
        strong &&
        before != null &&
        confirmedStop &&
        (multiple || turning || (abrupt && c.impactSamples >= 2));
    final emergency =
        score >= 70 &&
        (supportedFall || supportedImpact) &&
        (after == null || stopped);
    final check =
        (strong && before != null && (stopped || after == null || abrupt)) ||
        (moderate && stopped && (abrupt || c.tilt >= 55)) ||
        fall ||
        (strong && turning && multiple);
    if (!emergency && !check) {
      if (elapsed >= 15000 || (elapsed >= 5000 && !moderate && !fall)) {
        _candidate = null;
      }
      return null;
    }
    if (!emergency && elapsed < (stopped ? 5000 : 15000)) return null;
    if (emergency && !fall && elapsed < 5000) return null;
    _candidate = null;
    final result = CrashEvent(
      peakG: c.peak,
      speedBeforeKmh: before,
      at: c.start,
      kind: fall ? CrashKind.fall : CrashKind.impact,
      risk: emergency ? CrashRisk.emergency : CrashRisk.check,
      score: score,
      evidence: {
        'rotation': c.spin,
        'tilt': c.tilt,
        'deceleration': c.deceleration,
        'impacts': c.impacts,
        'impactSamples': c.impactSamples,
        'dispersion': noise,
        'elapsedMs': elapsed,
        'after': ?after,
      },
    );
    onLog?.call(
      '${result.kind.name} ${result.risk.name} score=$score ${result.evidence}',
    );
    return result;
  }
}

extension _Latest<T> on Iterable<T> {
  T? lastWhereOrNull(bool Function(T) accept) {
    T? result;
    for (final item in this) {
      if (accept(item)) result = item;
    }
    return result;
  }
}
