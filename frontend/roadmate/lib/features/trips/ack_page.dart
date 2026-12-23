part of '../../main.dart';

bool isAckLink(Uri uri) => uri.pathSegments.firstOrNull == 'ack';

/// Private contact link. Loading or refreshing the map never sends a POST.
class AckPage extends StatefulWidget {
  const AckPage({required this.api, required this.link, super.key});
  final RoadMateApi api;
  final Uri link;

  @override
  State<AckPage> createState() => _AckPageState();
}

class _AckPageState extends State<AckPage> {
  Timer? timer;
  String? token;
  Map<String, dynamic>? info;
  bool fetching = false, sending = false, done = false, invalid = false;
  String? error;

  @override
  void initState() {
    super.initState();
    final parts = widget.link.pathSegments.where((s) => s.isNotEmpty).toList();
    if (!isAckLink(widget.link) ||
        parts.length != 2 ||
        !_trackingTokenPattern.hasMatch(parts.last)) {
      invalid = true;
      return;
    }
    token = parts.last.toLowerCase();
    unawaited(_refresh());
    timer = Timer.periodic(
      const Duration(seconds: 15),
      (_) => unawaited(_refresh()),
    );
  }

  @override
  void dispose() {
    timer?.cancel();
    super.dispose();
  }

  void _failed(Object e) {
    if (e is RoadMateApiException && [404, 410].contains(e.statusCode)) {
      timer?.cancel();
      invalid = true;
      info = null;
    } else {
      error = sending
          ? 'Chưa nhận được xác nhận từ máy chủ. Hãy thử lại.'
          : 'Không cập nhật được thông tin. Hãy thử lại.';
    }
  }

  Future<void> _refresh() async {
    if (fetching || sending || invalid || done) return;
    setState(() => fetching = true);
    try {
      final data = await widget.api.previewAck(token!);
      if (!mounted || done || sending) return;
      info = data;
      error = null;
      done = data['ackedAt'] != null;
      if (done) timer?.cancel();
    } on Object catch (e) {
      if (mounted && !done && !sending) _failed(e);
    } finally {
      if (mounted) setState(() => fetching = false);
    }
  }

  Future<void> _confirm() async {
    if (sending || done || invalid || info == null) return;
    setState(() {
      sending = true;
      error = null;
    });
    try {
      await widget.api.confirmAck(token!);
      if (!mounted) return;
      timer?.cancel();
      done = true;
    } on Object catch (e) {
      if (mounted) _failed(e);
    } finally {
      if (mounted) setState(() => sending = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final data = info;
    final lat = asDouble(data?['lat']), lng = asDouble(data?['lng']);
    final fix = parseTime(data?['liveAt']);
    final raised = parseTime(data?['raisedAt']);
    final stale = fix == null || DateTime.now().difference(fix).inMinutes >= 2;
    return Scaffold(
      appBar: AppBar(title: const Text('RoadMate · Liên hệ khẩn cấp')),
      body: SafeArea(
        child: Align(
          alignment: Alignment.topCenter,
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 600),
            child: ListView(
              padding: const EdgeInsets.all(20),
              children: [
                if (invalid)
                  const Text(
                    'Liên kết không hợp lệ, đã hết hạn hoặc cảnh báo đã kết thúc.',
                  )
                else if (done) ...[
                  const Icon(
                    Icons.check_circle_outline,
                    size: 64,
                    color: Colors.teal,
                  ),
                  const SizedBox(height: 16),
                  Text(
                    'Đã xác nhận liên lạc',
                    style: Theme.of(context).textTheme.headlineSmall,
                    textAlign: TextAlign.center,
                  ),
                  const SizedBox(height: 12),
                  const Text(
                    'Bạn sẽ không nhận thêm lời nhắc cho cảnh báo này. Xác nhận của bạn không đóng cảnh báo của người đi đường.',
                  ),
                ] else ...[
                  if (data != null) ...[
                    Text(
                      alertTypeLabel(data['alertType'] as String?),
                      style: Theme.of(context).textTheme.headlineSmall,
                    ),
                    Text(
                      [
                        data['ownerName'],
                        if (raised != null)
                          '${formatClock(raised)} · ${formatDate(raised)}',
                      ].whereType<String>().join(' · '),
                    ),
                    const SizedBox(height: 16),
                    if (lat != null && lng != null) ...[
                      SizedBox(
                        height: 240,
                        child: ClipRRect(
                          borderRadius: BorderRadius.circular(16),
                          child: _TrackingMap(
                            current: LatLng(lat, lng),
                            destination: null,
                            planned: const [],
                            traveled: const [],
                            stale: stale,
                          ),
                        ),
                      ),
                      const SizedBox(height: 8),
                      Text(
                        fix == null
                            ? 'Vị trí ghi nhận trong cảnh báo'
                            : 'Vị trí cập nhật lúc ${formatClock(fix)} · ${formatDate(fix)}',
                      ),
                      SelectableText(
                        '${lat.toStringAsFixed(6)}, ${lng.toStringAsFixed(6)}',
                        style: Theme.of(context).textTheme.bodySmall,
                      ),
                    ],
                    const Divider(height: 32),
                    const Text(
                      'Chỉ xác nhận khi bạn đã liên lạc được với người đi đường. Thao tác này chỉ dừng lời nhắc gửi cho bạn.',
                    ),
                    const SizedBox(height: 16),
                    FilledButton.icon(
                      onPressed: sending ? null : _confirm,
                      icon: const Icon(Icons.check),
                      label: Text(
                        sending ? 'Đang xác nhận…' : 'Đã liên lạc được',
                      ),
                    ),
                  ] else if (fetching)
                    const LinearProgressIndicator(),
                  if (error != null) ...[
                    Text(error!),
                    TextButton(
                      onPressed: fetching || sending ? null : _refresh,
                      child: const Text('Tải lại'),
                    ),
                  ],
                ],
              ],
            ),
          ),
        ),
      ),
    );
  }
}
