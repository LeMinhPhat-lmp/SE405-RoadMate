part of '../../main.dart';

/// Displays the runtime deadline. Disposing this page cannot cancel it.
class CrashAlertPage extends StatefulWidget {
  const CrashAlertPage({required this.runtime, required this.crash, super.key});
  final TripRuntime runtime;
  final CrashEvent crash;

  static Route<void> route(TripRuntime runtime, CrashEvent crash) =>
      MaterialPageRoute(
        fullscreenDialog: true,
        builder: (_) => CrashAlertPage(runtime: runtime, crash: crash),
      );

  @override
  State<CrashAlertPage> createState() => _CrashAlertPageState();
}

class _CrashAlertPageState extends State<CrashAlertPage> {
  CrashIncident get incident => widget.runtime.incident;
  bool get automatic => widget.crash.risk == CrashRisk.emergency;
  Timer? timer;
  bool closing = false;

  @override
  void initState() {
    super.initState();
    timer = Timer.periodic(const Duration(milliseconds: 250), (_) {
      if (!mounted || closing) return;
      if (widget.runtime.alerts.active || incident.event != widget.crash) {
        closing = true;
        timer?.cancel();
        final navigator = Navigator.of(context);
        if (widget.runtime.alerts.active) {
          unawaited(
            navigator.pushReplacement(AlertActivePage.route(widget.runtime)),
          );
        } else {
          navigator.pop();
        }
      } else {
        setState(() {});
      }
    });
  }

  @override
  void dispose() {
    timer?.cancel();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final seconds = incident.secondsLeft;
    final sending = incident.sending || widget.runtime.alerts.active;
    final names = widget.runtime.recipients
        .take(2)
        .map((contact) => contact['name'])
        .join(' và ');
    return PopScope(
      canPop: false,
      child: Scaffold(
        backgroundColor: RoadMateColors.danger,
        body: SafeArea(
          child: LayoutBuilder(
            builder: (context, box) => SingleChildScrollView(
              child: ConstrainedBox(
                constraints: BoxConstraints(minHeight: box.maxHeight),
                child: Padding(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 28,
                    vertical: 16,
                  ),
                  child: IntrinsicHeight(
                    child: Column(
                      children: [
                        Align(
                          alignment: Alignment.centerLeft,
                          child: Chip(
                            backgroundColor: Colors.white24,
                            side: BorderSide.none,
                            avatar: const Icon(
                              Icons.volume_up,
                              color: Colors.white,
                              size: 16,
                            ),
                            label: Text(
                              incident.simulation
                                  ? 'Mô phỏng · Không gửi SOS'
                                  : automatic
                                  ? 'Đếm ngược gửi cảnh báo'
                                  : 'Chỉ kiểm tra an toàn',
                              style: TextStyle(color: Colors.white),
                            ),
                          ),
                        ),
                        const Spacer(),
                        SizedBox(
                          width: 220,
                          height: 220,
                          child: Stack(
                            fit: StackFit.expand,
                            children: [
                              CircularProgressIndicator(
                                value:
                                    seconds / CrashIncident.countdown.inSeconds,
                                strokeWidth: 10,
                                color: Colors.white,
                                backgroundColor: Colors.white24,
                              ),
                              Center(
                                child: Column(
                                  mainAxisSize: MainAxisSize.min,
                                  children: [
                                    Text(
                                      '$seconds',
                                      style: const TextStyle(
                                        color: Colors.white,
                                        fontSize: 72,
                                        fontWeight: FontWeight.w900,
                                      ),
                                    ),
                                    const Text(
                                      'giây',
                                      style: TextStyle(color: Colors.white70),
                                    ),
                                  ],
                                ),
                              ),
                            ],
                          ),
                        ),
                        const SizedBox(height: 28),
                        const Text(
                          'Bạn có ổn không?',
                          style: TextStyle(
                            color: Colors.white,
                            fontSize: 30,
                            fontWeight: FontWeight.w900,
                          ),
                        ),
                        const SizedBox(height: 10),
                        Text(
                          '${widget.crash.kind == CrashKind.fall ? 'Nghi xe bị ngã' : 'Nghi có va chạm'} (${widget.crash.peakG.toStringAsFixed(1)}g). '
                          '${incident.simulation
                              ? "Chế độ thử sẽ không gửi cảnh báo."
                              : automatic
                              ? "Nếu không phản hồi, ứng dụng sẽ thử gửi cảnh báo cho ${names.isEmpty ? 'liên hệ khẩn cấp' : names}."
                              : "Màn hình sẽ tự đóng. Chỉ gửi SOS nếu bạn chọn cần giúp."}',
                          textAlign: TextAlign.center,
                          style: const TextStyle(
                            color: Colors.white,
                            fontSize: 15,
                          ),
                        ),
                        const Spacer(),
                        SizedBox(
                          width: double.infinity,
                          height: 64,
                          child: FilledButton.icon(
                            style: FilledButton.styleFrom(
                              backgroundColor: Colors.white,
                              foregroundColor: RoadMateColors.danger,
                            ),
                            onPressed: sending
                                ? null
                                : widget.runtime.dismissCrash,
                            icon: const Icon(Icons.check),
                            label: const Text(
                              'Tôi ổn',
                              style: TextStyle(fontSize: 18),
                            ),
                          ),
                        ),
                        const SizedBox(height: 12),
                        SizedBox(
                          width: double.infinity,
                          height: 60,
                          child: OutlinedButton.icon(
                            style: OutlinedButton.styleFrom(
                              foregroundColor: Colors.white,
                              side: const BorderSide(
                                color: Colors.white,
                                width: 2,
                              ),
                            ),
                            onPressed: sending ? null : incident.requestHelp,
                            icon: const Icon(Icons.phone),
                            label: Text(
                              incident.simulation
                                  ? 'Kết thúc thử'
                                  : sending
                                  ? 'Đang gửi…'
                                  : 'Cần giúp ngay',
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
