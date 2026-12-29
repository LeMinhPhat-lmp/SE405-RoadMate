part of '../main.dart';

/// A deadline belongs to a trip, even if the navigator is unavailable. Only
/// an emergency may promote itself to the existing durable alert queue.
class CrashIncident {
  CrashIncident(
    this.alerts, {
    required this.onChanged,
    required this.onLog,
    DateTime Function()? clock,
  }) : now = clock ?? DateTime.now;
  static const storageKey = 'pending_mounted_crash';
  static const countdown = Duration(seconds: 30);
  final SafetyAlertController alerts;
  final VoidCallback onChanged;
  final void Function(String) onLog;
  final DateTime Function() now;
  CrashEvent? event;
  String? _trip;
  Position? _fallback;
  bool simulation = false;
  DateTime? _deadline;
  Timer? _timer;
  bool _disposed = false;
  bool sending = false;
  bool get active => event != null;
  int get secondsLeft => _deadline == null
      ? 0
      : (_deadline!.difference(now()).inMilliseconds / 1000).ceil().clamp(
          0,
          countdown.inSeconds,
        );
  Future<void> _writes = Future.value();

  Future<void> _save() {
    final value = event == null
        ? null
        : jsonEncode({
            'trip': _trip,
            'position': _fallback?.toJson(),
            'deadline': _deadline!.toUtc().toIso8601String(),
            'event': event!.toJson(),
          });
    return _writes = _writes
        .then((_) async {
          final prefs = await SharedPreferences.getInstance();
          final ok = value == null
              ? await prefs.remove(storageKey)
              : await prefs.setString(storageKey, value);
          if (!ok) onLog('incident storage unavailable');
        })
        .catchError((Object e) {
          onLog('incident storage: $e');
        });
  }

  Future<void> begin(
    String trip,
    CrashEvent crash, {
    Position? fallback,
    bool simulate = false,
  }) {
    if (active || alerts.active || _disposed) return Future.value();
    _trip = trip;
    simulation = simulate;
    _fallback = fallback != null && usableCrashLocation(fallback, now())
        ? fallback
        : null;
    event = crash;
    _deadline = now().add(countdown);
    final write = simulation ? Future<void>.value() : _save();
    checkDeadline();
    onChanged();
    return write;
  }

  Future<void> restore(String? activeTrip) async {
    final prefs = await SharedPreferences.getInstance();
    final saved = prefs.getString(storageKey);
    if (_disposed || saved == null || active) return;
    try {
      final json = jsonDecode(saved) as Map;
      if (activeTrip == null || activeTrip != json['trip'] || alerts.active) {
        await _save();
        return;
      }
      _deadline = DateTime.parse(json['deadline']);
      event = CrashEvent.fromJson(json['event']);
      _trip = activeTrip;
      if (json['position'] != null) {
        _fallback = Position.fromMap(json['position']);
      }
    } on Object catch (e) {
      event = null;
      _trip = null;
      _fallback = null;
      onLog('invalid incident: $e');
      await _save();
      return;
    }
    checkDeadline();
    onChanged();
  }

  void checkDeadline() {
    _timer?.cancel();
    if (_disposed || !active || sending) return;
    final delay = _deadline!.difference(now());
    if (delay > Duration.zero) {
      _timer = Timer(delay, checkDeadline);
    } else if (event!.risk == CrashRisk.emergency) {
      unawaited(requestHelp());
    } else {
      unawaited(dismiss());
    }
  }

  Future<void> requestHelp() async {
    if (!active || sending || _disposed) return;
    if (simulation) {
      await dismiss();
      return;
    }
    sending = true;
    _timer?.cancel();
    // Take ownership synchronously. The queue persists before doing I/O.
    try {
      await alerts.raise(_trip!, 'crash', fallback: _fallback);
    } on Object catch (e) {
      onLog('crash alert handoff: $e');
    } finally {
      sending = false;
      if (!_disposed) await dismiss();
    }
  }

  Future<void> dismiss() async {
    if (sending || !active) return;
    _timer?.cancel();
    event = null;
    _deadline = null;
    _trip = null;
    _fallback = null;
    final write = simulation ? Future<void>.value() : _save();
    simulation = false;
    if (!_disposed) onChanged();
    await write;
  }

  void dispose() {
    _disposed = true;
    _timer?.cancel();
  }
}
