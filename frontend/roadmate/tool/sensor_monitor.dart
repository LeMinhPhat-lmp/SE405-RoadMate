// Run the monitor alone on a phone without authentication or an active trip.
// flutter run -t tool/sensor_monitor.dart
import 'package:flutter/material.dart';
import 'package:roadmate/main.dart' show RoadMateTheme, SensorMonitorPage;

void main() => runApp(
  MaterialApp(
    debugShowCheckedModeBanner: false,
    theme: RoadMateTheme.light(),
    darkTheme: RoadMateTheme.dark(),
    home: const SensorMonitorPage(),
  ),
);
