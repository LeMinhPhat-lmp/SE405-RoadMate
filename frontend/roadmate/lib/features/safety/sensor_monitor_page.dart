part of '../../main.dart';

/// The trip runtime is only observed to keep tests separate from active rides.
class SensorMonitorPage extends StatelessWidget {
  const SensorMonitorPage({
    super.key,
    this.runtime,
    this.sensitivity,
    this.samples,
    this.positions,
  });

  final TripRuntime? runtime;
  final String? sensitivity;
  final Stream<AccelerometerEvent>? samples;
  final Stream<Position>? positions;

  @override
  Widget build(BuildContext context) {
    final monitor = _SensorMonitor(
      samples,
      positions,
      crashThresholdG(sensitivity),
    );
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

/// Both modes use a private detector. Only stationary trials inject speed.
/// Results have no connection to the trip runtime or emergency services.
class _SensorTrial {
  _SensorTrial.stationary(bool stop)
    : startedAt = null,
      simulatedAfter = stop ? 0 : 40,
      detector = CrashDetector(thresholdG: stationaryThreshold);

  _SensorTrial.walk(double speed, double threshold, this.startedAt)
    : simulatedAfter = null,
      detector = CrashDetector(thresholdG: threshold, minSpeedBeforeKmh: speed);

  static const stationaryThreshold = 1.3;
  static const maxFixAge = Duration(seconds: 3);
  final double? simulatedAfter;
  final CrashDetector detector;
  bool get walking => simulatedAfter == null;
  final DateTime? startedAt;
  DateTime? impact;
  bool? accepted;
  double peak = 0;
  double progress = 0;
  double? before;
  double? after;
  double? currentSpeed;
  DateTime? _lastFix;
  (DateTime, double?)? _pending;
  String? error;

  void addPosition(Position fix) {
    if (!walking || accepted != null) return;
    final time = fix.timestamp;
    if (time.isBefore(startedAt!) ||
        (_lastFix != null && !time.isAfter(_lastFix!)) ||
        (_pending != null && !time.isAfter(_pending!.$1))) {
      return;
    }
    // A platform may use 0 as a placeholder when speed is unavailable.
    final valid =
        fix.hasSpeed && fix.speed.isFinite && fix.speed >= 0 && !fix.isMocked;
    _pending = (time, valid ? fix.speed * 3.6 : null);
  }

  void _readSpeed(DateTime at) {
    final pending = _pending;
    if (pending != null && !pending.$1.isAfter(at)) {
      _pending = null;
      _lastFix = pending.$1;
      currentSpeed = pending.$2;
      if (currentSpeed != null && at.difference(_lastFix!) <= maxFixAge) {
        detector.addSpeed(currentSpeed!, _lastFix!);
      }
    }
    final last = _lastFix;
    if (last == null || at.difference(last) > maxFixAge) currentSpeed = null;
    if (impact == null) {
      before = currentSpeed == null ? null : detector._maxRecentSpeed(at);
    } else {
      after = last != null && last.isAfter(impact!) ? currentSpeed : null;
    }
  }

  void add(AccelerometerEvent sample, double g) {
    if (accepted != null) return;
    final at = sample.timestamp;
    if (walking) {
      _readSpeed(at);
      // Never open a trial from a stale reading, or accept an old zero as
      // evidence that the walker stopped after the acceleration peak.
      detector.enabled = impact == null ? currentSpeed != null : after != null;
    } else if (impact == null) {
      before = 40;
      detector.addSpeed(40, at);
    }
    // Show the peak from the eligible interval, not from handling the phone
    // before the speed condition was met. The detector makes the decision.
    peak = impact == null && (before ?? 0) <= detector.minSpeedBeforeKmh
        ? 0
        : math.max(peak, g);
    final event = detector.addAcceleration(sample.x, sample.y, sample.z, at);
    if (impact == null) {
      if (!detector.isEvaluating) return;
      impact = at;
      if (!walking) {
        after = simulatedAfter;
        detector.addSpeed(after!, at);
      }
    }
    progress =
        (at.difference(impact!).inMilliseconds /
                detector.stillnessWindow.inMilliseconds)
            .clamp(0.0, 1.0);
    if (!detector.isEvaluating) accepted = event != null;
  }
}

class _SensorMonitor extends StatefulWidget {
  const _SensorMonitor(this.samples, this.positions, this.rideThreshold);
  final Stream<AccelerometerEvent>? samples;
  final Stream<Position>? positions;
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
  StreamSubscription<Position>? walkGps;
  bool walking = false;
  double minSpeed = 5;
  double threshold = 1.3;
  double get graphThreshold =>
      walking ? threshold : _SensorTrial.stationaryThreshold;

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
      if (gap.isNegative || gap > const Duration(seconds: 1)) {
        _reset(keepResult: true);
      }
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
    final run = trial;
    if (run != null && run.accepted == null) {
      run.add(sample, g);
      if (run.accepted != null) _stopWalkGps();
    }
  }

  void _reset({bool keepResult = false}) {
    _stopWalkGps();
    if (!keepResult || trial?.accepted == null) trial = null;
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
    _reset(keepResult: true);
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

  // Read only in the foreground. Do not filter out fixes when the user stops.
  Stream<Position> _positions() async* {
    if (!await Geolocator.isLocationServiceEnabled()) {
      throw StateError('Hãy bật GPS rồi thử lại.');
    }
    var permission = await Geolocator.checkPermission();
    if (permission == LocationPermission.denied) {
      permission = await Geolocator.requestPermission();
    }
    if (permission != LocationPermission.whileInUse &&
        permission != LocationPermission.always) {
      throw StateError(
        'Hãy cấp quyền vị trí chính xác trong Cài đặt rồi thử lại.',
      );
    }
    if (!mounted) return;
    final settings = Platform.isAndroid
        ? AndroidSettings(
            accuracy: LocationAccuracy.high,
            distanceFilter: 0,
            intervalDuration: const Duration(seconds: 1),
          )
        : AppleSettings(
            accuracy: LocationAccuracy.high,
            distanceFilter: 0,
            activityType: ActivityType.fitness,
            allowBackgroundLocationUpdates: false,
          );
    yield* Geolocator.getPositionStream(locationSettings: settings);
  }

  void _startWalk() {
    final run = _SensorTrial.walk(minSpeed, threshold, latest!.timestamp);
    trial = run;
    void fail(Object error) {
      if (!mounted || trial != run || run.accepted != null) return;
      _stopWalkGps();
      setState(() {
        run.error = error is StateError
            ? error.message
            : 'Không nhận được GPS. Kiểm tra quyền vị trí rồi thử lại.';
        run.accepted = false;
      });
    }

    walkGps = (widget.positions ?? _positions()).listen(
      run.addPosition,
      onError: fail,
      onDone: () => fail(StateError('GPS đã ngắt. Hãy thử lại.')),
      cancelOnError: true,
    );
    if (Platform.isAndroid || Platform.isIOS) unawaited(WakelockPlus.enable());
  }

  void _stopWalkGps() {
    if (walkGps == null) return;
    unawaited(walkGps!.cancel());
    walkGps = null;
    if (Platform.isAndroid || Platform.isIOS) unawaited(WakelockPlus.disable());
  }

  @override
  Widget build(BuildContext context) {
    final sample = latest;
    final run = trial;
    final active = run != null && run.accepted == null;
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        SegmentedButton<bool>(
          segments: const [
            ButtonSegment(
              value: false,
              icon: Icon(Icons.sensors),
              label: Text('Tại chỗ'),
            ),
            ButtonSegment(
              value: true,
              icon: Icon(Icons.directions_walk),
              label: Text('Đi bộ · GPS'),
            ),
          ],
          showSelectedIcon: false,
          selected: {walking},
          onSelectionChanged: active
              ? null
              : (values) => setState(() {
                  walking = values.single;
                  trial = null;
                  gps = null;
                }),
        ),
        const SizedBox(height: 6),
        if (walking) _walkCard(run, active),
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
        if (!walking) ...[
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
                    'Gia tốc thật, tốc độ giả lập. Ngưỡng thử ${_SensorTrial.stationaryThreshold} g · '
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
                            trial = active
                                ? null
                                : _SensorTrial.stationary(stop);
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
                  onChanged: (enabled) => setState(
                    () => gps = enabled
                        ? _positions().map(
                            (fix) => !fix.hasSpeed || fix.speed < 0
                                ? double.nan
                                : fix.speed * 3.6,
                          )
                        : null,
                  ),
                );
              },
            ),
          ),
        ],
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
                child: CustomPaint(painter: _Trace(history, graphThreshold)),
              ),
              const SizedBox(height: 4),
              Text(
                '8 giây gần nhất   ·   Đường vàng = $graphThreshold g',
                style: const TextStyle(color: RoadMateColors.amber),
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

  Widget _walkCard(_SensorTrial? run, bool active) {
    final theme = Theme.of(context);
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text('Đi bộ · Không gửi SOS', style: theme.textTheme.titleMedium),
            const SizedBox(height: 4),
            const Text('GPS và gia tốc kế thật · Chỉ hiển thị trên máy'),
            const SizedBox(height: 12),
            if (run == null) ...[
              Text('Tốc độ trước khi dừng > ${minSpeed.round()} km/h'),
              Slider(
                min: 3,
                max: 15,
                divisions: 12,
                value: minSpeed,
                label: '${minSpeed.round()} km/h',
                onChanged: (v) => setState(() => minSpeed = v.roundToDouble()),
              ),
              Text('Ngưỡng gia tốc ≥ $threshold g'),
              Slider(
                min: 1.1,
                max: 4,
                divisions: 29,
                value: threshold,
                label: '$threshold g',
                onChanged: (v) =>
                    setState(() => threshold = (v * 10).round() / 10),
              ),
              const Text(
                'Bật vị trí chính xác và giữ màn hình này mở. Đi bộ vượt ngưỡng, dừng lại, nhấc nhẹ máy rồi giữ yên 5 giây. Không đập hoặc thả máy.',
              ),
            ] else ...[
              if (active)
                Text(
                  run.currentSpeed == null
                      ? 'Đang chờ tốc độ GPS…'
                      : 'GPS  ${run.currentSpeed!.toStringAsFixed(1)} km/h',
                  style: theme.textTheme.titleLarge,
                ),
              const SizedBox(height: 8),
              _result(run),
            ],
            const SizedBox(height: 12),
            FilledButton.icon(
              onPressed: latest == null
                  ? null
                  : () => setState(() {
                      if (active) {
                        _stopWalkGps();
                        trial = null;
                      } else {
                        _startWalk();
                      }
                    }),
              icon: Icon(active ? Icons.close : Icons.directions_walk),
              label: Text(
                active
                    ? 'Hủy lần thử'
                    : run == null
                    ? 'Bắt đầu đi bộ'
                    : 'Thử lại',
              ),
            ),
            if (run != null && !active)
              TextButton(
                onPressed: () => setState(() => trial = null),
                child: const Text('Đổi ngưỡng thử'),
              ),
          ],
        ),
      ),
    );
  }

  Widget _result(_SensorTrial run) {
    final hit = run.impact != null;
    final detector = run.detector;
    final before = run.before;
    final after = run.after;
    final fast = before != null && before > detector.minSpeedBeforeKmh;
    final threshold = detector.thresholdG;
    final message =
        run.error ??
        switch (run.accepted) {
          true =>
            run.walking
                ? 'Đủ 4 điều kiện · Không gửi SOS'
                : 'Phát hiện va chạm thử',
          false when run.walking && after == null =>
            'Thiếu tốc độ GPS mới sau chuyển động',
          false => 'Không đủ điều kiện va chạm',
          null when hit => 'Giữ yên điện thoại trong 5 giây…',
          null when run.walking && run.currentSpeed == null =>
            'Chờ tín hiệu GPS ngoài trời',
          null when run.walking && !fast =>
            'Đi bộ vượt ${detector.minSpeedBeforeKmh.round()} km/h',
          null when run.walking =>
            'Dừng lại rồi nhấc nhẹ máy trong vòng 10 giây',
          null => 'Nhấc nhẹ điện thoại để vượt $threshold g',
        };
    String speed(double? value) =>
        value == null ? '—' : value.toStringAsFixed(2);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Semantics(
          liveRegion: true,
          child: Text(
            message,
            style: TextStyle(
              fontWeight: FontWeight.bold,
              color: run.accepted == null
                  ? null
                  : run.accepted!
                  ? Theme.of(context).colorScheme.primary
                  : RoadMateColors.warningText(context),
            ),
          ),
        ),
        const SizedBox(height: 8),
        LinearProgressIndicator(value: run.progress),
        const SizedBox(height: 8),
        _check(
          before == null ? null : fast,
          'Đỉnh tốc độ 10 giây · ${speed(before)} km/h (cần > ${detector.minSpeedBeforeKmh.round()})',
        ),
        _check(
          !fast ? null : hit,
          'Đỉnh gia tốc · ${run.peak.toStringAsFixed(2)} g (cần ≥ $threshold g)',
        ),
        _check(
          after == null ? null : after < detector.maxSpeedAfterKmh,
          'Sau chuyển động · ${speed(after)} km/h (cần < ${detector.maxSpeedAfterKmh.round()})',
        ),
        _check(
          run.progress == 1 ? detector.isStill : null,
          'Điện thoại ổn định · ${(run.progress * detector.stillnessWindow.inSeconds).toStringAsFixed(1)}/5 giây',
        ),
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
            ? Theme.of(context).colorScheme.onSurfaceVariant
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
  _Trace(this.samples, this.threshold);
  final double threshold;
  static const span = Duration(seconds: 8);
  final List<(DateTime, double)> samples;

  @override
  void paint(Canvas canvas, Size size) {
    final ceiling = samples.fold<double>(
      math.max(2, threshold + 0.3),
      (max, point) => math.max(max, point.$2),
    );
    double y(double g) => size.height - 2 - (size.height - 4) * g / ceiling;
    final paint = Paint()..style = PaintingStyle.stroke;
    for (final g in [0.0, 1.0, threshold]) {
      paint.color = g == threshold ? RoadMateColors.amber : Colors.white24;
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
