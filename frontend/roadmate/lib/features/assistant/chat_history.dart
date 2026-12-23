part of '../../main.dart';

class _ChatHistory extends StatefulWidget {
  const _ChatHistory({
    required this.api,
    required this.currentId,
    required this.onDeleted,
  });

  final RoadMateApi api;
  final String? currentId;
  final ValueChanged<String> onDeleted;

  @override
  State<_ChatHistory> createState() => _ChatHistoryState();
}

class _ChatHistoryState extends State<_ChatHistory> {
  final _sessions = <ChatSession>[];
  String? _cursor;
  bool _loading = false;
  bool _failed = false;
  String? _deleting;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _failed = false;
    });
    try {
      final page = await widget.api.chatSessions(cursor: _cursor);
      if (!mounted) return;
      _sessions.addAll(page.items);
      _cursor = page.nextCursor;
    } on Object {
      _failed = true;
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  Future<void> _delete(ChatSession session) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialog) => AlertDialog(
        title: const Text('Xóa cuộc trò chuyện?'),
        content: Text('Toàn bộ tin nhắn trong “${session.title}” sẽ bị xóa.'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialog, false),
            child: const Text('Hủy'),
          ),
          TextButton(
            onPressed: () => Navigator.pop(dialog, true),
            style: TextButton.styleFrom(
              foregroundColor: Theme.of(dialog).colorScheme.error,
            ),
            child: const Text('Xóa'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    setState(() => _deleting = session.id);
    final onDeleted = widget.onDeleted;
    try {
      await widget.api.deleteChatSession(session.id);
      onDeleted(session.id);
      _sessions.remove(session);
    } on Object {
      if (mounted) {
        await showDialog<void>(
          context: context,
          builder: (dialog) => AlertDialog(
            title: const Text('Chưa xóa được cuộc trò chuyện'),
            content: const Text('Vui lòng thử lại sau.'),
            actions: [
              TextButton(
                onPressed: () => Navigator.pop(dialog),
                child: const Text('Đóng'),
              ),
            ],
          ),
        );
      }
    } finally {
      if (mounted) setState(() => _deleting = null);
    }
  }

  @override
  Widget build(BuildContext context) => SafeArea(
    child: Column(
      children: [
        ListTile(
          title: Text(
            'Lịch sử trò chuyện',
            style: Theme.of(context).textTheme.titleLarge,
          ),
          trailing: CloseButton(onPressed: () => Navigator.pop(context)),
        ),
        const Divider(height: 1),
        Expanded(
          child: ListView.builder(
            itemCount: _sessions.length + 1,
            itemBuilder: (context, index) {
              if (index == _sessions.length) {
                if (_loading) {
                  return const Center(
                    child: Padding(
                      padding: EdgeInsets.all(24),
                      child: CircularProgressIndicator(),
                    ),
                  );
                }
                if (_failed || _cursor != null) {
                  return Column(
                    children: [
                      if (_failed) const Text('Không tải được lịch sử.'),
                      TextButton(
                        onPressed: _load,
                        child: Text(_failed ? 'Thử lại' : 'Xem thêm'),
                      ),
                    ],
                  );
                }
                return _sessions.isEmpty
                    ? const EmptyState(text: 'Chưa có cuộc trò chuyện nào.')
                    : const SizedBox.shrink();
              }
              final session = _sessions[index];
              final time = session.lastMessageAt;
              return ListTile(
                selected: widget.currentId == session.id,
                leading: Icon(
                  session.tripId == null
                      ? Icons.chat_bubble_outline
                      : Icons.route_outlined,
                ),
                title: Text(
                  session.title,
                  maxLines: 2,
                  overflow: TextOverflow.ellipsis,
                ),
                subtitle: Text('${formatDate(time)} · ${formatClock(time)}'),
                onTap: _deleting == null
                    ? () => Navigator.pop(context, session)
                    : null,
                trailing: _deleting == session.id
                    ? const SizedBox.square(
                        dimension: 20,
                        child: CircularProgressIndicator(strokeWidth: 2),
                      )
                    : IconButton(
                        tooltip: 'Xóa cuộc trò chuyện',
                        onPressed: _deleting == null
                            ? () => _delete(session)
                            : null,
                        icon: const Icon(Icons.delete_outline),
                      ),
              );
            },
          ),
        ),
      ],
    ),
  );
}
