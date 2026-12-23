part of '../../main.dart';

class AssistantPage extends StatefulWidget {
  const AssistantPage({
    required this.api,
    this.tripId,
    this.tripTitle,
    super.key,
  });

  final RoadMateApi api;
  final String? tripId;
  final String? tripTitle;

  @override
  State<AssistantPage> createState() => _AssistantPageState();
}

class _AssistantPageState extends State<AssistantPage> {
  // The server validates the trimmed message in UTF-16 code units.
  static const _maxLength = 4000;
  final _input = TextEditingController();
  final _scroll = ScrollController(keepScrollOffset: false);
  final _messages = <ChatMessage>[];
  final _drafts = <String?, String>{};
  ChatSession? _session;
  String? _pending;
  String? _sendError;
  bool _loading = false;
  bool _loadFailed = false;

  bool get _busy => _loading || _pending != null;
  String? get _tripId => _session == null ? widget.tripId : _session!.tripId;

  @override
  void dispose() {
    _input.dispose();
    _scroll.dispose();
    super.dispose();
  }

  void _changeSession(ChatSession? next) {
    FocusScope.of(context).unfocus();
    setState(() {
      _drafts[_session?.id] = _input.text;
      _session = next;
      _input.text = _drafts.remove(next?.id) ?? '';
      _messages.clear();
      _sendError = null;
      _loadFailed = false;
    });
    if (next != null) _loadMessages(next);
  }

  Future<void> _loadMessages(ChatSession session) async {
    setState(() {
      _loading = true;
      _loadFailed = false;
      _messages.clear();
    });
    try {
      // The server pages oldest first. Reach the latest turn before replying.
      String? cursor;
      do {
        final page = await widget.api.chatMessages(session.id, cursor: cursor);
        if (!mounted) return;
        _messages.addAll(page.items);
        cursor = page.nextCursor;
      } while (cursor != null);
    } on Object {
      _loadFailed = true;
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  Future<void> _history() async {
    FocusScope.of(context).unfocus();
    final selected = await showModalBottomSheet<ChatSession>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (_) => FractionallySizedBox(
        heightFactor: .8,
        child: _ChatHistory(
          api: widget.api,
          currentId: _session?.id,
          onDeleted: (id) {
            if (!mounted) return;
            if (_session?.id == id) _changeSession(null);
            _drafts.remove(id);
          },
        ),
      ),
    );
    if (mounted && selected != null) _changeSession(selected);
  }

  Future<void> _send([String? suggestion]) async {
    if (_busy) return;
    if (suggestion != null && _input.text.trim().isNotEmpty) {
      final draft = '${_input.text}\n$suggestion';
      _input.value = TextEditingValue(
        text: draft,
        selection: TextSelection.collapsed(offset: draft.length),
      );
      return;
    }
    final content = (suggestion ?? _input.text).trim();
    if (content.isEmpty || content.length > _maxLength) return;
    FocusScope.of(context).unfocus();
    setState(() {
      _pending = content;
      _sendError = null;
      _input.clear();
    });
    if (_scroll.hasClients) _scroll.jumpTo(0);
    try {
      final reply = await widget.api.askAssistant(
        content,
        sessionId: _session?.id,
        tripId: _tripId,
      );
      if (!mounted) return;
      setState(() {
        _session = reply.session;
        _messages.addAll([reply.user, reply.assistant]);
        _pending = null;
      });
    } on Object catch (error) {
      if (!mounted) return;
      setState(() {
        _pending = null;
        _input.text = content;
        _sendError = switch (error) {
          RoadMateApiException(statusCode: 429) =>
            'Bạn đang gửi quá nhanh. Hãy đợi một lát.',
          RoadMateApiException(statusCode: 401) =>
            'Phiên đăng nhập đã hết hạn. Hãy đăng nhập lại.',
          RoadMateApiException(statusCode: 404) =>
            'Không tìm thấy cuộc trò chuyện hoặc chuyến đi.',
          RoadMateApiException(statusCode: 500, :final traceId) =>
            'Máy chủ gặp lỗi (500). Vui lòng thử lại sau.'
                '${traceId == null ? '' : '\nMã tra cứu: $traceId'}',
          RoadMateApiException(statusCode: 502 || 503) => _providerError(error),
          RoadMateApiException(statusCode: null) =>
            'Mất kết nối. Kiểm tra lịch sử trước khi gửi lại.',
          _ => 'RoadMate AI chưa thể trả lời. Vui lòng thử lại.',
        };
      });
    }
  }

  String _providerError(RoadMateApiException error) {
    // Older servers report a Gemini 404 as a generic provider error.
    final reason = switch (error.code) {
      'LLM_PROVIDER_ERROR' when error.message == 'Gemini trả về HTTP 404.' =>
        'Gemini không tìm thấy mô hình hoặc địa chỉ API (404).',
      'LLM_ENDPOINT_NOT_FOUND' => 'Không tìm thấy mô hình hoặc địa chỉ API.',
      'LLM_MODEL_UNAVAILABLE' => 'Mô hình AI không khả dụng cho yêu cầu này.',
      'LLM_KEY_REJECTED' => 'Dịch vụ AI từ chối xác thực của máy chủ.',
      'LLM_NOT_CONFIGURED' => 'Máy chủ chưa cấu hình dịch vụ AI.',
      'LLM_BAD_REQUEST' => 'Dịch vụ AI từ chối yêu cầu (400).',
      'LLM_EMPTY_RESPONSE' => 'AI không trả về nội dung. Hãy thử hỏi ngắn hơn.',
      'LLM_TIMEOUT' => 'AI phản hồi quá chậm. Vui lòng thử lại.',
      'LLM_UNREACHABLE' => 'Máy chủ không kết nối được với dịch vụ AI.',
      _ => 'Dịch vụ AI đang gặp sự cố. Vui lòng thử lại sau.',
    };
    return [
      reason,
      if (error.traceId != null) 'Mã tra cứu: ${error.traceId}',
    ].join('\n');
  }

  @override
  Widget build(BuildContext context) {
    final tripId = _tripId;
    final subtitle = tripId == null
        ? _session?.title
        : tripId == widget.tripId
        ? widget.tripTitle ?? 'Chuyến đang đi'
        : 'Chuyến đi đã liên kết';
    return Scaffold(
      appBar: AppBar(
        title: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'RoadMate AI',
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
            ),
            if (subtitle != null)
              Row(
                children: [
                  if (tripId != null)
                    const Padding(
                      padding: EdgeInsets.only(right: 4),
                      child: Icon(Icons.route_outlined, size: 14),
                    ),
                  Flexible(
                    child: Text(
                      subtitle,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(
                        fontSize: 12,
                        color: Colors.white70,
                      ),
                    ),
                  ),
                ],
              ),
          ],
        ),
        actions: [
          IconButton(
            tooltip: 'Lịch sử trò chuyện',
            onPressed: _busy ? null : _history,
            icon: const Icon(Icons.history),
          ),
          IconButton(
            tooltip: 'Cuộc trò chuyện mới',
            onPressed: _busy || _session == null
                ? null
                : () => _changeSession(null),
            icon: const Icon(Icons.add_comment_outlined),
          ),
        ],
      ),
      body: SafeArea(
        child: Column(
          children: [
            Expanded(child: _conversation()),
            if (!_loading && !_loadFailed) _composer(),
          ],
        ),
      ),
    );
  }

  Widget _conversation() {
    if (_loading) return const Center(child: CircularProgressIndicator());
    if (_loadFailed) {
      return Center(
        child: TextButton.icon(
          onPressed: () => _loadMessages(_session!),
          icon: const Icon(Icons.refresh),
          label: const Text('Không tải được tin nhắn. Thử lại'),
        ),
      );
    }
    if (_messages.isEmpty && _pending == null && _sendError == null) {
      return _welcome();
    }
    return ListView.builder(
      controller: _scroll,
      reverse: true,
      padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 12),
      keyboardDismissBehavior: ScrollViewKeyboardDismissBehavior.onDrag,
      itemCount: _messages.length + 1,
      itemBuilder: (context, index) {
        if (index == 0) {
          if (_pending != null) {
            return Column(
              children: [
                _ChatBubble(content: _pending!, fromUser: true),
                const ListTile(
                  leading: SizedBox.square(
                    dimension: 18,
                    child: CircularProgressIndicator(strokeWidth: 2),
                  ),
                  title: Text('RoadMate AI đang trả lời…'),
                ),
              ],
            );
          }
          if (_sendError != null) {
            return Card(
              child: ListTile(
                title: SelectableText(_sendError!),
                trailing: TextButton(
                  onPressed: _send,
                  child: const Text('Thử lại'),
                ),
              ),
            );
          }
          return const SizedBox.shrink();
        }
        final message = _messages[_messages.length - index];
        return _ChatBubble(
          content: message.content,
          fromUser: message.fromUser,
        );
      },
    );
  }

  Widget _welcome() {
    final theme = Theme.of(context);
    final linked = _tripId != null;
    return Center(
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(20),
        child: Column(
          children: [
            CircleAvatar(
              radius: 34,
              backgroundColor: theme.colorScheme.primaryContainer,
              child: Icon(
                Icons.auto_awesome_rounded,
                size: 32,
                color: theme.colorScheme.onPrimaryContainer,
              ),
            ),
            const SizedBox(height: 16),
            Text(
              linked ? 'Bạn muốn hỏi gì về chuyến đi?' : 'Bạn sắp đi đâu?',
              textAlign: TextAlign.center,
              style: theme.textTheme.headlineSmall?.copyWith(
                fontWeight: FontWeight.bold,
              ),
            ),
            const SizedBox(height: 8),
            Text(
              linked
                  ? 'AI có thể tham khảo lộ trình của bạn. Chỉ nhắn tin khi đã dừng xe an toàn.'
                  : 'Hỏi RoadMate AI để chuẩn bị cho chuyến đi của bạn.',
              textAlign: TextAlign.center,
              style: TextStyle(color: theme.colorScheme.onSurfaceVariant),
            ),
            const SizedBox(height: 20),
            for (final (icon, prompt) in [
              if (linked)
                (Icons.route_outlined, 'Tóm tắt lộ trình của tôi')
              else
                (Icons.map_outlined, 'Gợi ý lịch trình phượt cuối tuần'),
              (
                Icons.backpack_outlined,
                linked
                    ? 'Tôi cần mang gì cho chuyến này?'
                    : 'Đi phượt hai ngày cần mang gì?',
              ),
              (
                Icons.local_cafe_outlined,
                linked
                    ? 'Gợi ý điểm nghỉ dọc đường'
                    : 'Nên nghỉ bao lâu khi đi đường dài?',
              ),
            ])
              Card(
                clipBehavior: Clip.antiAlias,
                child: ListTile(
                  leading: Icon(icon, color: theme.colorScheme.primary),
                  title: Text(prompt),
                  trailing: const Icon(Icons.arrow_outward, size: 18),
                  onTap: () => _send(prompt),
                ),
              ),
          ],
        ),
      ),
    );
  }

  Widget _composer() => Padding(
    padding: const EdgeInsets.fromLTRB(12, 6, 12, 12),
    child: Row(
      crossAxisAlignment: CrossAxisAlignment.end,
      children: [
        Expanded(
          child: TextField(
            controller: _input,
            enabled: !_busy,
            minLines: 1,
            maxLines: 4,
            onChanged: (_) {
              if (_sendError != null) setState(() => _sendError = null);
            },
            decoration: const InputDecoration(hintText: 'Hỏi RoadMate AI…'),
          ),
        ),
        const SizedBox(width: 8),
        ValueListenableBuilder(
          valueListenable: _input,
          builder: (_, value, _) {
            final length = value.text.trim().length;
            if (length > _maxLength) {
              return Text(
                '$length/$_maxLength',
                style: TextStyle(color: Theme.of(context).colorScheme.error),
              );
            }
            return IconButton.filled(
              tooltip: 'Gửi',
              onPressed: _busy || length == 0 ? null : _send,
              icon: const Icon(Icons.arrow_upward_rounded),
            );
          },
        ),
      ],
    ),
  );
}

class _ChatBubble extends StatelessWidget {
  const _ChatBubble({required this.content, required this.fromUser});
  final String content;
  final bool fromUser;

  @override
  Widget build(BuildContext context) {
    final colors = Theme.of(context).colorScheme;
    if (fromUser) {
      return Align(
        alignment: Alignment.centerRight,
        child: Container(
          constraints: BoxConstraints(
            maxWidth: MediaQuery.sizeOf(context).width * .78,
          ),
          margin: const EdgeInsets.symmetric(vertical: 8),
          padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 12),
          decoration: BoxDecoration(
            color: colors.primary,
            borderRadius: BorderRadius.circular(18),
          ),
          child: Text(
            content,
            style: TextStyle(color: colors.onPrimary, fontSize: 16),
          ),
        ),
      );
    }
    return Card(
      child: Padding(
        padding: const EdgeInsets.fromLTRB(16, 4, 16, 16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Icon(
                  Icons.auto_awesome_rounded,
                  color: colors.primary,
                  size: 18,
                ),
                const SizedBox(width: 8),
                Expanded(
                  child: Text(
                    'RoadMate AI',
                    style: TextStyle(
                      color: colors.primary,
                      fontWeight: FontWeight.bold,
                    ),
                  ),
                ),
                IconButton(
                  tooltip: 'Sao chép',
                  icon: const Icon(Icons.copy_outlined, size: 18),
                  onPressed: () async {
                    await Clipboard.setData(ClipboardData(text: content));
                    if (context.mounted) {
                      ScaffoldMessenger.of(context).showSnackBar(
                        const SnackBar(content: Text('Đã sao chép')),
                      );
                    }
                  },
                ),
              ],
            ),
            MarkdownBody(
              data: content,
              // Never fetch image URLs generated by the model.
              imageBuilder: (_, _, alt) => Text(alt ?? ''),
            ),
          ],
        ),
      ),
    );
  }
}
