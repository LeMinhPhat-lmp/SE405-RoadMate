part of '../../main.dart';

/// The trip runtime is only observed to keep tests separate from active rides.
class SensorMonitorPage extends StatelessWidget {
  const SensorMonitorPage({
    super.key,
    this.runtime,
    this.sensitivity,
    this.samples,
  });

  final TripRuntime? runtime;
  final String? sensitivity;
  final Stream<AccelerometerEvent>? samples;

  @override
  Widget build(BuildContext context) {
    final monitor = _SensorMonitor(samples, crashThresholdG(sensitivity));
    final ride = runtime;
    return Scaffold(
      appBar: AppBar(title: const Text('Cảm biến trực tiếp')),
      body: SafeArea(
        child: ride == null
            ? monitor
            : ListenableBuilder(
                listenable: ride,
                child: monitor,
                builder: (_, child) =>
                    ride.isTracking || ride.activeTripId != null
                    ? const Center(
                        child: Padding(
                          padding: EdgeInsets.all(24),
                          child: Text(
                            'Chuyến đi đang được theo dõi. Chỉ thử cảm biến khi không có chuyến đang chạy.',
                          ),
                        ),
                      )
                    : child!,
              ),
      ),
    );
  }
}

/// Only the speed is synthetic. An actual accelerometer sample must open the
/// detector's evaluation window. The result stays local to this page.
class _SensorTrial {
  _SensorTrial(this.stop);
  static const threshold = 1.3;
  static const speedBefore = 40.0;
  final bool stop;
  final detector = CrashDetector(thresholdG: threshold);
  DateTime? impact;
  bool? accepted;
  double peak = 0;
  double progress = 0;

  void add(AccelerometerEvent sample, double g) {
    if (accepted != null) return;
    final at = sample.timestamp;
    peak = math.max(peak, g);
    if (impact == null) detector.addSpeed(speedBefore, at);
    final event = detector.addAcceleration(sample.x, sample.y, sample.z, at);
    if (impact == null) {
      if (!detector.isEvaluating) return;
      impact = at;
      detector.addSpeed(stop ? 0 : speedBefore, at);
    }
    progress =
        (at.difference(impact!).inMilliseconds /
                detector.stillnessWindow.inMilliseconds)
            .clamp(0.0, 1.0);
    if (!detector.isEvaluating) accepted = event != null;
  }
}

class _SensorMonitor extends StatefulWidget {
  const _SensorMonitor(this.samples, this.rideThreshold);
  final Stream<AccelerometerEvent>? samples;
  final double rideThreshold;

  @override
  State<_SensorMonitor> createState() => _SensorMonitorState();
}

class _SensorMonitorState extends State<_SensorMonitor>
    with WidgetsBindingObserver {
  StreamSubscription<AccelerometerEvent>? subscription;
  Timer? refresh;
  DateTime? received;
  AccelerometerEvent? latest;
  final history = <(DateTime, double)>[];
  double peak = 0;
  int count = 0;
  bool failed = false;
  bool stop = true;
  _SensorTrial? trial;
  Stream<double>? gps;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    _start();
  }

  void _start() {
    failed = false;
    received = DateTime.now();
    final stream =
        widget.samples ??
        accelerometerEventStream(samplingPeriod: SensorInterval.gameInterval);
    subscription = stream.listen(
      _sample,
      onError: (Object _) => _fail(),
      onDone: _fail,
      cancelOnError: true,
    );
    // Evaluate every sample, but only repaint the dashboard ten times per second.
    refresh = Timer.periodic(const Duration(milliseconds: 100), (_) {
      final timeout = latest == null ? 5 : 1;
      if (DateTime.now().difference(received!) > Duration(seconds: timeout)) {
        _fail();
      } else if (latest != null) {
        setState(() {});
      }
    });
  }

  void _sample(AccelerometerEvent sample) {
    final g = CrashDetector.magnitudeG(sample.x, sample.y, sample.z);
    if (!g.isFinite) return;
    final at = sample.timestamp;
    if (latest != null) {
      final gap = at.difference(latest!.timestamp);
      if (gap.isNegative || gap > const Duration(seconds: 1)) _reset();
    }
    received = DateTime.now();
    latest = sample;
    peak = math.max(peak, g);
    count++;
    history.add((at, g));
    while (history.length > 800 ||
        at.difference(history.first.$1) > _Trace.span) {
      history.removeAt(0);
    }
    trial?.add(sample, g);
  }

  void _reset() {
    trial = null;
    peak = 0;
    count = 0;
    history.clear();
    latest = null;
    received = DateTime.now();
  }

  void _stop() {
    refresh?.cancel();
    unawaited(subscription?.cancel());
    subscription = null;
    gps = null;
    _reset();
  }

  void _fail() {
    _stop();
    setState(() => failed = true);
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.paused ||
        state == AppLifecycleState.hidden) {
      setState(_stop);
    } else if (state == AppLifecycleState.resumed && subscription == null) {
      setState(_start);
    }
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    _stop();
    super.dispose();
  }

  // Optional readout only. No position is persisted or fed into a trial.
  Stream<double> _gpsSpeeds() async* {
    if (!await Geolocator.isLocationServiceEnabled()) {
      throw StateError('GPS disabled');
    }
    var permission = await Geolocator.checkPermission();
    if (permission == LocationPermission.denied) {
      permission = await Geolocator.requestPermission();
    }
    if (permission != LocationPermission.whileInUse &&
        permission != LocationPermission.always) {
      throw StateError('Location permission denied');
    }
    yield* Geolocator.getPositionStream(
      locationSettings: const LocationSettings(accuracy: LocationAccuracy.high),
    ).map((fix) => fix.speed < 0 ? double.nan : fix.speed * 3.6);
  }

  @override
  Widget build(BuildContext context) {
    final sample = latest;
    final run = trial;
    final active = run != null && run.accepted == null;
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        if (failed)
          Card(
            child: ListTile(
              title: const Text('Không nhận được dữ liệu gia tốc'),
              subtitle: const Text('Kiểm tra cảm biến trên điện thoại.'),
              trailing: TextButton(
                onPressed: () => setState(_start),
                child: const Text('Thử lại'),
              ),
            ),
          )
        else
          _readings(sample),
        Card(
          child: Padding(
            padding: const EdgeInsets.all(16),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Text(
                  'Thử tại chỗ · Không gửi SOS',
                  style: Theme.of(context).textTheme.titleMedium,
                ),
                const SizedBox(height: 6),
                Text(
                  'Gia tốc thật, tốc độ giả lập. Ngưỡng thử ${_SensorTrial.threshold} g · '
                  'Khi đi ${widget.rideThreshold.toStringAsFixed(1)} g.',
                ),
                const SizedBox(height: 10),
                SegmentedButton<bool>(
                  showSelectedIcon: false,
                  segments: const [
                    ButtonSegment(value: true, label: Text('40 → 0 km/h')),
                    ButtonSegment(value: false, label: Text('40 → 40 km/h')),
                  ],
                  selected: {stop},
                  onSelectionChanged: active
                      ? null
                      : (values) => setState(() {
                          stop = values.single;
                          trial = null;
                        }),
                ),
                const SizedBox(height: 12),
                if (run == null)
                  const Text(
                    'Bấm bắt đầu, nhấc nhẹ điện thoại rồi giữ yên 5 giây. Không thả rơi hoặc va đập máy.',
                  )
                else
                  _result(run),
                const SizedBox(height: 12),
                FilledButton.icon(
                  onPressed: sample == null
                      ? null
                      : () => setState(() {
                          trial = active ? null : _SensorTrial(stop);
                        }),
                  icon: Icon(active ? Icons.close : Icons.play_arrow_rounded),
                  label: Text(
                    active
                        ? 'Hủy lần thử'
                        : run == null
                        ? 'Bắt đầu thử'
                        : 'Thử lại',
                  ),
                ),
              ],
            ),
          ),
        ),
        Card(
          child: StreamBuilder<double>(
            stream: gps,
            builder: (_, snapshot) {
              final speed = snapshot.data;
              return SwitchListTile(
                title: Text(
                  gps == null
                      ? 'Xem tốc độ GPS thật'
                      : snapshot.hasError
                      ? 'Kiểm tra GPS và quyền vị trí'
                      : speed == null
                      ? 'Đang tìm tín hiệu GPS…'
                      : speed.isFinite
                      ? 'GPS · ${speed.toStringAsFixed(1)} km/h'
                      : 'GPS chưa có tốc độ',
                ),
                subtitle: const Text('Chỉ để xem, không dùng cho lần thử.'),
                value: gps != null,
                onChanged: (enabled) =>
                    setState(() => gps = enabled ? _gpsSpeeds() : null),
              );
            },
          ),
        ),
      ],
    );
  }

  Widget _readings(AccelerometerEvent? sample) {
    String axis(double? value) => value?.toStringAsFixed(2) ?? '—';
    final current = history.isEmpty ? null : history.last.$2;
    return Card(
      color: RoadMateColors.ink,
      child: Padding(
        padding: const EdgeInsets.fromLTRB(16, 8, 12, 16),
        child: DefaultTextStyle(
          style: const TextStyle(
            color: Colors.white,
            fontSize: 13,
            fontFeatures: [FontFeature.tabularFigures()],
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Row(
                children: [
                  Icon(
                    Icons.sensors,
                    color: sample == null
                        ? Colors.white54
                        : RoadMateColors.primary,
                  ),
                  const SizedBox(width: 8),
                  Expanded(
                    child: Text(
                      sample == null
                          ? 'Đang chờ cảm biến…'
                          : 'Gia tốc kế · $count mẫu',
                    ),
                  ),
                  IconButton(
                    onPressed: () => setState(_reset),
                    color: Colors.white,
                    tooltip: 'Đặt lại số đo',
                    icon: const Icon(Icons.restart_alt),
                  ),
                ],
              ),
              Wrap(
                spacing: 16,
                crossAxisAlignment: WrapCrossAlignment.center,
                children: [
                  Text(
                    '${axis(current)} g',
                    style: const TextStyle(
                      fontSize: 32,
                      fontWeight: FontWeight.bold,
                    ),
                  ),
                  Text('Đỉnh  ${axis(sample == null ? null : peak)} g'),
                ],
              ),
              const SizedBox(height: 8),
              SizedBox(
                height: 88,
                child: CustomPaint(painter: _Trace(history)),
              ),
              const SizedBox(height: 4),
              const Text(
                '8 giây gần nhất   ·   Đường vàng = ${_SensorTrial.threshold} g',
                style: TextStyle(color: RoadMateColors.amber),
              ),
              const Divider(color: Colors.white24, height: 24),
              Wrap(
                spacing: 14,
                children: [
                  Text('X  ${axis(sample?.x)}'),
                  Text('Y  ${axis(sample?.y)}'),
                  Text('Z  ${axis(sample?.z)}'),
                  const Text('m/s²'),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }

  Widget _result(_SensorTrial run) {
    final hit = run.impact != null;
    final detector = run.detector;
    final still = detector.isStill;
    final after = detector.latestSpeedKmh;
    final stopped = after < detector.maxSpeedAfterKmh;
    final message = switch (run.accepted) {
      true => 'Phát hiện va chạm thử',
      false => 'Không đủ điều kiện va chạm',
      null =>
        hit
            ? 'Giữ yên điện thoại trong 5 giây…'
            : 'Nhấc nhẹ điện thoại để vượt ${_SensorTrial.threshold} g',
    };
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(message, style: const TextStyle(fontWeight: FontWeight.bold)),
        const SizedBox(height: 8),
        LinearProgressIndicator(value: run.progress),
        const SizedBox(height: 8),
        _check(
          _SensorTrial.speedBefore > detector.minSpeedBeforeKmh,
          'Trước va chạm · ${_SensorTrial.speedBefore.round()} km/h (cần > ${detector.minSpeedBeforeKmh.round()})',
        ),
        _check(
          hit,
          'Đỉnh lần thử · ${run.peak.toStringAsFixed(2)} g (ngưỡng ${detector.thresholdG} g)',
        ),
        _check(
          hit ? stopped : null,
          'Sau va chạm · ${hit ? after.round() : "—"} km/h (cần < ${detector.maxSpeedAfterKmh.round()})',
        ),
        _check(still, 'Điện thoại ổn định'),
      ],
    );
  }

  Widget _check(bool? passed, String label) => Row(
    children: [
      Icon(
        passed == null
            ? Icons.more_horiz
            : passed
            ? Icons.check_circle
            : Icons.cancel_outlined,
        size: 18,
        color: passed == null
            ? RoadMateColors.muted
            : passed
            ? Theme.of(context).colorScheme.primary
            : RoadMateColors.warningText(context),
      ),
      const SizedBox(width: 8),
      Expanded(child: Text(label)),
    ],
  );
}

class _Trace extends CustomPainter {
  _Trace(this.samples);
  static const span = Duration(seconds: 8);
  final List<(DateTime, double)> samples;

  @override
  void paint(Canvas canvas, Size size) {
    final ceiling = samples.fold<double>(
      2,
      (max, point) => math.max(max, point.$2),
    );
    double y(double g) => size.height - 2 - (size.height - 4) * g / ceiling;
    final paint = Paint()..style = PaintingStyle.stroke;
    for (final g in [0.0, 1.0, _SensorTrial.threshold]) {
      paint.color = g == _SensorTrial.threshold
          ? RoadMateColors.amber
          : Colors.white24;
      canvas.drawLine(Offset(0, y(g)), Offset(size.width, y(g)), paint);
    }
    if (samples.isEmpty) return;
    final end = samples.last.$1;
    final path = ui.Path();
    for (final (time, value) in samples) {
      final x =
          size.width *
          (1 - end.difference(time).inMicroseconds / span.inMicroseconds);
      if (time == samples.first.$1) {
        path.moveTo(x, y(value));
      } else {
        path.lineTo(x, y(value));
      }
    }
    canvas.drawPath(
      path,
      paint
        ..color = RoadMateColors.primary
        ..strokeWidth = 2,
    );
  }

  @override
  bool shouldRepaint(_Trace oldDelegate) => true;
}
