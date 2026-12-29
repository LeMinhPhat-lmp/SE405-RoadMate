import 'dart:convert';
import 'dart:io';

import 'package:roadmate/services/crash_detection_service.dart';

/// Run locally with dart tool/replay_crashes.dart file1.json file2.json ...
void main(List<String> paths) {
  if (paths.isEmpty) {
    stderr.writeln('Pass one or more mounted sensor JSON files.');
    exitCode = 64;
    return;
  }
  for (final path in paths) {
    final data = File(path).readAsStringSync();
    final json = jsonDecode(data) as Map;
    final events = CrashTrace.replay(data);
    stdout.writeln(
      jsonEncode({
        'file': path,
        'label': json['label'],
        'events': events.map((e) => e.toJson()).toList(),
        'sensitivity': {
          for (final s in ['low', 'medium', 'high'])
            s: CrashTrace.replay(
              data,
              threshold: crashThresholdG(s),
            ).map((e) => e.risk.name).toList(),
        },
      }),
    );
  }
}
