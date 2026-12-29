part of 'crash_detection_service.dart';

/// Explicitly opt in per trip. Relative timestamps only, no coordinates,
/// account identifiers, or automatic transmission. Preserve callback order.
class CrashTrace {
  final _rows = Queue<List<Object?>>();
  bool recording = false;
  bool get hasSamples => _rows.isNotEmpty;
  void clear() => _rows.clear();

  void _add(DateTime at, String kind, double? x, [double? y, double? z]) {
    if (!recording) return;
    final t = at.microsecondsSinceEpoch;
    _rows.add([t, kind, x, ?y, ?z]);
    while (_rows.length > 8000 || t - (_rows.first[0] as int) > 25000000) {
      _rows.removeFirst();
    }
  }

  String export(double threshold, String label) {
    final origin = _rows.first[0] as int;
    return jsonEncode({
      'version': 1,
      'threshold': threshold,
      'label': label,
      'samples': _rows
          .map((r) => [(r.first as int) - origin, ...r.skip(1)])
          .toList(),
    });
  }

  static List<CrashEvent> replay(String data, {double? threshold}) {
    final json = jsonDecode(data) as Map;
    if (json['version'] != 1) {
      throw const FormatException('Unknown trace version');
    }
    final detector = CrashDetector(
      thresholdG: threshold ?? (json['threshold'] as num).toDouble(),
    );
    final events = <CrashEvent>[];
    for (final row in json['samples'] as List) {
      final at = DateTime.fromMicrosecondsSinceEpoch(
        row[0] as int,
        isUtc: true,
      );
      double axis(int i) => (row[i] as num).toDouble();
      switch (row[1]) {
        case 'a':
          final event = detector.addAcceleration(axis(2), axis(3), axis(4), at);
          if (event != null) events.add(event);
        case 'g':
          detector.addGyroscope(axis(2), axis(3), axis(4), at);
        case 's':
          detector.addSpeed(row[2] == null ? null : axis(2), at);
        default:
          throw const FormatException('Unknown sample');
      }
    }
    return events;
  }
}
