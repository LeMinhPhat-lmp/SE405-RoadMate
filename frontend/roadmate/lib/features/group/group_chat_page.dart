part of '../../main.dart';

/// RM/26 – group chat: preset quick messages, free text and "share my
/// location". Periodic reconciliation also works without SignalR.
class GroupChatPage extends StatefulWidget {
  const GroupChatPage({
    required this.api,
    required this.group,
    required this.myUserId,
    this.runtime,
    this.pickPhoto,
    this.pollInterval = const Duration(seconds: 4),
    super.key,
  });
  final RoadMateApi api;
  final Map<String, dynamic> group;
  final String? myUserId;
  final TripRuntime? runtime;
  final Duration pollInterval;
  final Future<XFile?> Function()? pickPhoto;

  @override
  State<GroupChatPage> createState() => _GroupChatPageState();
}

class _GroupChatPageState extends State<GroupChatPage> {
  final text = TextEditingController();
  final scroll = ScrollController();
  final List<Map<String, dynamic>> messages = [];
  Timer? _poll;
  late final live = _ChatConnection(widget.api, groupId, _event);
  final online = <String>{};
  final typing = <String, String>{};
  final expiry = <String, Timer>{};
  _Json? reply;
  ImageProvider? _uploading;
  // Keep only the most recent local preview outside the visible bubbles.
  ({String id, ImageProvider image})? _sentPhoto;

  void _clearConversation() {
    messages.clear();
    _sentPhoto = null;
    _uploading = null;
    reply = null;
  }

  String? lastRead;
  void _markRead() {
    final user = widget.myUserId;
    if (user == null ||
        !scroll.hasClients ||
        scroll.position.extentAfter > 32 ||
        _revoked ||
        ModalRoute.of(context)?.isCurrent != true) {
      return;
    }
    final latest = messages.reversed
        .where((m) => m['isDeleted'] != true)
        .firstOrNull;
    final id = latest?['id'];
    if (id == null || id == lastRead) return;
    lastRead = id;
    unawaited(_remember(user, id));
  }

  Future<void> _remember(String user, String id) async {
    try {
      final key = _seenKey(user, groupId);
      final prefs = await SharedPreferences.getInstance();
      if (lastRead == id) await prefs.setString(key, id);
    } catch (_) {
      // The conversation remains usable without device storage.
    }
  }

  void _event(String name, _Json event) {
    if (!mounted || _revoked) return;
    final user = event['userId'];
    setState(() {
      switch (name) {
        case 'offline':
          online.clear();
          typing.clear();
        case 'GroupPresence':
          online
            ..clear()
            ..addAll((event['userIds'] as List).cast<String>());
        case 'MemberPresenceChanged':
          if (event['isOnline'] == true) {
            online.add(user);
          } else {
            online.remove(user);
            typing.remove(user);
          }
        case 'MemberTyping':
          if (user == widget.myUserId) return;
          expiry.remove(user)?.cancel();
          if (event['isTyping'] == true) {
            typing[user] = event['userName'];
            expiry[user] = Timer(const Duration(seconds: 4), () {
              if (mounted) setState(() => typing.remove(user));
            });
          } else {
            typing.remove(user);
          }
        case 'RemovedFromGroup':
          _revoked = true;
          online.clear();
          _clearConversation();
          typing.clear();
          _poll?.cancel();
          unawaited(live.close());
          error = 'Bạn không còn quyền xem cuộc trò chuyện.';
        case 'MessageDeleted':
          _deleted(event['messageId']);
        case 'MessageReceived':
          typing.remove(event['senderId']);
          if (!messages.any((m) => m['id'] == event['id'])) {
            messages.add(event);
            if (!scroll.hasClients || scroll.position.extentAfter < 80) {
              _scrollToEnd();
            }
          }
        case 'sync':
          unawaited(_fetch());
      }
    });
  }

  void _deleted(String id) {
    for (final m in messages) {
      if (m['id'] == id) {
        m['isDeleted'] = true;
        m.remove('mediaUrl');
        m.remove('text');
      }
      if (m['replyTo']?['id'] == id) m.remove('replyTo');
    }
    if (_sentPhoto?.id == id) _sentPhoto = null;
    if (reply?['id'] == id) reply = null;
  }

  Future<void> _options(_Json m) async {
    if (m['isDeleted'] == true) return;
    final action = await showModalBottomSheet<String>(
      context: context,
      builder: (ctx) => SafeArea(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            ListTile(
              leading: const Icon(Icons.reply),
              title: const Text('Trả lời'),
              onTap: () => Navigator.pop(ctx, 'reply'),
            ),
            if (m['senderId'] == widget.myUserId ||
                widget.group['leaderId'] == widget.myUserId)
              ListTile(
                leading: const Icon(Icons.delete_outline),
                title: const Text('Xoá tin nhắn'),
                onTap: () => Navigator.pop(ctx, 'delete'),
              ),
          ],
        ),
      ),
    );
    if (!mounted || _revoked) return;
    if (action == 'reply') setState(() => reply = m);
    if (action == 'delete' && await _confirm(context, 'Xoá tin nhắn?', 'Xoá')) {
      try {
        await widget.api._request(
          'DELETE',
          '/groups/$groupId/messages/${m['id']}',
        );
        if (mounted) setState(() => _deleted(m['id']));
      } catch (e) {
        if (mounted) _notice(context, e);
      }
    }
  }

  bool loading = true;
  bool sending = false;
  bool _polling = false;
  String? error;

  String get groupId => widget.group['id'] as String;

  @override
  void initState() {
    super.initState();
    scroll.addListener(_markRead);
    unawaited(_fetch());
    unawaited(live.start());
    _poll = Timer.periodic(widget.pollInterval, (_) => unawaited(_fetch()));
  }

  @override
  void dispose() {
    _poll?.cancel();
    unawaited(live.close());
    for (final timer in expiry.values) {
      timer.cancel();
    }
    text.dispose();
    scroll.dispose();
    super.dispose();
  }

  // Only an acknowledged page can move the cursor. A local send may arrive
  // ahead of unread peer messages. Re-read the last page to pick up deletions.
  String? _cursor;
  bool _revoked = false;
  Future<void> _fetch() async {
    if (_polling || _revoked) return;
    _polling = true;
    try {
      var more = true;
      while (more && mounted) {
        final page = await widget.api.groupMessagePage(
          groupId,
          cursor: _cursor,
        );
        if (!mounted || _revoked) return;
        final fresh = (page['items'] as List).cast<Map<String, dynamic>>();
        final next = page['nextCursor'] as String?;
        more = page['hasMore'] == true && next != null && next != _cursor;
        if (more) _cursor = next;
        final follow = !scroll.hasClients || scroll.position.extentAfter < 80;
        final byId = {for (final m in messages) m['id']: m};
        final before = byId.length;
        for (final item in fresh) {
          final id = item['id'];
          if (byId[id]?['isDeleted'] == true) continue;
          if (item['isDeleted'] == true && byId.containsKey(id)) _deleted(id);
          byId[id] = item;
        }
        setState(() {
          messages
            ..clear()
            ..addAll(byId.values)
            ..sort((a, b) {
              final order = DateTime.parse(a['createdAt'])
                  .compareTo(DateTime.parse(b['createdAt']));
              return order != 0
                  ? order
                  : (a['id'] as String).compareTo(b['id']);
            });
          error = null;
          loading = false;
        });
        if (follow && messages.length > before) _scrollToEnd();
      }
    } on Object catch (exception) {
      if (!mounted || _revoked) return;
      setState(() {
        _revoked =
            exception is RoadMateApiException &&
            [403, 404].contains(exception.statusCode);
        if (_revoked) {
          online.clear();
          typing.clear();
          _clearConversation();
          unawaited(live.close());
          _poll?.cancel();
        }
        error = _revoked
            ? 'Bạn không còn quyền xem cuộc trò chuyện.'
            : 'Đang kết nối lại · Tin nhắn có thể chưa cập nhật';
        loading = false;
      });
    } finally {
      _polling = false;
    }
  }

  void _scrollToEnd() {
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted && scroll.hasClients) {
        _markRead();
        scroll.animateTo(
          scroll.position.maxScrollExtent,
          duration: const Duration(milliseconds: 250),
          curve: Curves.easeOut,
        );
      }
    });
  }

  Future<void> _send({
    required String type,
    String? quickType,
    String? body,
    double? lat,
    double? lng,
  }) async {
    if (!mounted || _revoked || sending) return;
    setState(() => sending = true);
    try {
      String? media;
      if (type == 'image') {
        final photo =
            await (widget.pickPhoto?.call() ??
                ImagePicker().pickImage(
                  source: ImageSource.gallery,
                  maxWidth: 1800,
                  maxHeight: 1800,
                  imageQuality: 85,
                  requestFullMetadata: false,
                ));
        if (photo == null || _revoked || !mounted) return;
        if (await photo.length() > 10 * 1024 * 1024) {
          throw 'Vui lòng chọn ảnh tối đa 10 MB.';
        }
        final bytes = await photo.readAsBytes();
        if (_revoked || !mounted) return;
        setState(() => _uploading = _thumbnail(MemoryImage(bytes)));
        media = await widget.api.uploadFile(
          '/groups/$groupId/chat/upload-url',
          XFile.fromData(bytes, name: photo.name, mimeType: photo.mimeType),
        );
        if (_revoked || !mounted) return;
      }
      final message = await widget.api.sendGroupMessage(
        groupId,
        type: type,
        clientId: '$type-${DateTime.now().microsecondsSinceEpoch}',
        quickType: quickType,
        mediaPath: media,
        replyToMessageId: reply?['id'],
        text: body,
        lat: lat,
        lng: lng,
      );
      if (!mounted || _revoked) return;
      setState(() {
        reply = null;
        live.typing('');
        if (_uploading != null &&
            !messages.any(
              (m) => m['id'] == message['id'] && m['isDeleted'] == true,
            )) {
          _sentPhoto = (id: message['id'], image: _uploading!);
        }
        if (!messages.any((item) => item['id'] == message['id'])) {
          messages.add(message);
        }
      });
      if (type == 'text' && text.text.trim() == body) text.clear();
      _scrollToEnd();
    } on Object catch (exception) {
      if (mounted) {
        ScaffoldMessenger.of(
          context,
        ).showSnackBar(SnackBar(content: Text('Không gửi được: $exception')));
      }
    } finally {
      if (mounted) {
        setState(() {
          sending = false;
          _uploading = null;
        });
      }
    }
  }

  Future<void> _sendLocation() async {
    LatLng? point = widget.runtime?.latestPoint;
    if (point == null) {
      try {
        final position = await currentPositionWithPermission();
        point = LatLng(position.latitude, position.longitude);
      } on Object catch (exception) {
        if (mounted) {
          ScaffoldMessenger.of(context)
              .showSnackBar(SnackBar(content: Text('$exception')));
        }
        return;
      }
    }
    await _send(type: 'location', lat: point.latitude, lng: point.longitude);
  }

  @override
  Widget build(BuildContext context) {
    final members = groupMembers(widget.group);
    final route = _joined([
      widget.group['meeting']?['name'] ?? widget.group['originName'],
      widget.group['destName'],
    ], ' → ');

    return Scaffold(
      appBar: AppBar(
        title: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              widget.group['name'] as String? ?? 'Nhóm',
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
            ),
            Text(
              '${members.length} thành viên${live.joined ? ' · Trực tuyến' : ' '}${online.isEmpty ? '' : ' · ${online.length} đang hoạt động'}',
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(fontSize: 13, color: Colors.white70),
            ),
          ],
        ),
      ),
      body: Column(
        children: [
          if (!_revoked &&
              route.isNotEmpty &&
              MediaQuery.viewInsetsOf(context).bottom == 0)
            Container(
              color: Theme.of(context).colorScheme.primaryContainer,
              padding: const EdgeInsets.all(12),
              child: Row(
                children: [
                  const Icon(Icons.push_pin_outlined, size: 18),
                  const SizedBox(width: 8),
                  Expanded(
                    child: Text(
                      route,
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
                ],
              ),
            ),
          if (live.joined && online.isNotEmpty)
            SizedBox(
              height: 36,
              child: ListView(
                scrollDirection: Axis.horizontal,
                padding: const EdgeInsets.symmetric(horizontal: 12),
                children: [
                  for (final member in members.where(
                    (m) => online.contains(m['userId']),
                  ))
                    Padding(
                      padding: const EdgeInsets.only(right: 12),
                      child: Row(
                        children: [
                          const Icon(
                            Icons.circle,
                            size: 9,
                            color: Colors.green,
                          ),
                          const SizedBox(width: 5),
                          Text(member['name']),
                        ],
                      ),
                    ),
                ],
              ),
            ),
          if (error != null)
            Padding(
              padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 4),
              child: ErrorBanner(error!),
            ),
          Expanded(
            child: _revoked
                ? const SizedBox.shrink()
                : loading
                ? const Center(child: CircularProgressIndicator())
                : messages.isEmpty
                ? const EmptyState(
                    text:
                        'Chưa có tin nhắn. Gửi "Dừng nghỉ" hay "Hết xăng" '
                        'cho cả đoàn chỉ với 1 chạm.',
                  )
                : ListView.builder(
                    controller: scroll,
                    padding: const EdgeInsets.all(16),
                    itemCount: messages.length,
                    findChildIndexCallback: (key) {
                      final i = messages.indexWhere(
                        (m) => ValueKey(m['id']) == key,
                      );
                      return i < 0 ? null : i;
                    },
                    itemBuilder: (context, index) {
                      final message = messages[index];
                      return GestureDetector(
                        key: ValueKey(message['id']),
                        onLongPress: () => _options(message),
                        onDoubleTap: () => _options(message),
                        child: _MessageBubble(
                          message: message,
                          mine: message['senderId'] == widget.myUserId,
                          preview: _sentPhoto?.id == message['id']
                              ? _sentPhoto?.image
                              : null,
                        ),
                      );
                    },
                  ),
          ),
          if (!_revoked)
            SafeArea(
              top: false,
              child: Container(
                padding: const EdgeInsets.fromLTRB(12, 8, 12, 8),
                color: Theme.of(context).colorScheme.surface,
                child: Column(
                  children: [
                    if (_uploading != null)
                      Padding(
                        padding: const EdgeInsets.only(bottom: 8),
                        child: Row(
                          children: [
                            ClipRRect(
                              borderRadius: BorderRadius.circular(10),
                              child: Image(
                                image: _uploading!,
                                width: 54,
                                height: 54,
                                fit: BoxFit.cover,
                                errorBuilder: (_, _, _) =>
                                    const Icon(Icons.photo_outlined),
                              ),
                            ),
                            const SizedBox(width: 12),
                            const Expanded(child: Text('Đang gửi ảnh…')),
                            const Icon(Icons.cloud_upload_outlined),
                          ],
                        ),
                      ),
                    if (typing.isNotEmpty)
                      Text(
                        '${typing.values.join(', ')} đang nhập…',
                        maxLines: 1,
                      ),
                    if (reply != null)
                      ListTile(
                        dense: true,
                        title: Text('Trả lời ${reply!['senderName']}'),
                        subtitle: Text(
                          reply!['text'] ?? reply!['type'],
                          maxLines: 1,
                        ),
                        trailing: IconButton(
                          onPressed: () => setState(() => reply = null),
                          icon: const Icon(Icons.close),
                        ),
                      ),
                    if (MediaQuery.viewInsetsOf(context).bottom == 0)
                      SingleChildScrollView(
                        scrollDirection: Axis.horizontal,
                        child: Row(
                          children: [
                            for (final quick in QuickMessage.all)
                              Padding(
                                padding: const EdgeInsets.only(right: 6),
                                child: ActionChip(
                                  label: Text('${quick.emoji} ${quick.label}'),
                                  onPressed: sending
                                      ? null
                                      : () => _send(
                                          type: 'quick',
                                          quickType: quick.type,
                                        ),
                                ),
                              ),
                          ],
                        ),
                      ),
                    const SizedBox(height: 6),
                    Row(
                      children: [
                        IconButton(
                          tooltip: 'Gửi ảnh',
                          onPressed: sending
                              ? null
                              : () => _send(type: 'image'),
                          icon: const Icon(Icons.photo_outlined),
                        ),
                        IconButton(
                          tooltip: 'Gửi vị trí của tôi',
                          onPressed: sending ? null : _sendLocation,
                          icon: const Icon(Icons.my_location),
                        ),
                        Expanded(
                          child: TextField(
                            controller: text,
                            onChanged: live.typing,
                            minLines: 1,
                            maxLines: 3,
                            textInputAction: TextInputAction.send,
                            onSubmitted: (value) {
                              if (value.trim().isNotEmpty) {
                                unawaited(
                                  _send(type: 'text', body: value.trim()),
                                );
                              }
                            },
                            decoration: const InputDecoration(
                              hintText: 'Nhắn cho cả đoàn…',
                              isDense: true,
                            ),
                          ),
                        ),
                        IconButton.filled(
                          tooltip: 'Gửi',
                          onPressed: sending
                              ? null
                              : () {
                                  final value = text.text.trim();
                                  if (value.isNotEmpty) {
                                    unawaited(_send(type: 'text', body: value));
                                  }
                                },
                          icon: const Icon(Icons.send),
                        ),
                      ],
                    ),
                  ],
                ),
              ),
            ),
        ],
      ),
    );
  }
}

class _MessageBubble extends StatelessWidget {
  const _MessageBubble({
    required this.message,
    required this.mine,
    this.preview,
  });
  final ImageProvider? preview;
  final Map<String, dynamic> message;
  final bool mine;

  @override
  Widget build(BuildContext context) {
    final time = parseTime(message['createdAt']);
    final type = message['type'] as String?;
    final quick = QuickMessage.of(message['quickType'] as String?);
    final deleted = message['isDeleted'] == true;
    final lat = asDouble(message['lat']);
    final lng = asDouble(message['lng']);
    final highlight = quick?.type == 'need_help';

    Widget content;
    if (deleted) {
      content = const Text(
        'Tin nhắn đã bị xoá',
        style: TextStyle(fontStyle: FontStyle.italic),
      );
    } else if (type == 'location' && lat != null && lng != null) {
      content = InkWell(
        onTap: () => launchUrl(
          Uri.parse(googleMapsLink(lat, lng)),
          mode: LaunchMode.externalApplication,
        ),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            const Icon(Icons.place, size: 18),
            const SizedBox(width: 4),
            Flexible(
              child: Text(
                message['placeName'] as String? ??
                    'Đã chia sẻ vị trí · mở bản đồ',
                style: const TextStyle(decoration: TextDecoration.underline),
              ),
            ),
          ],
        ),
      );
    } else if (type == 'image') {
      content = _ChatPhoto(url: message['mediaUrl'], preview: preview);
    } else if (quick != null) {
      content = Text(
        '${quick.emoji} ${quick.label}',
        style: const TextStyle(fontWeight: FontWeight.w700),
      );
    } else {
      content = Text(message['text'] as String? ?? '');
    }

    final bubbleColor = highlight
        ? RoadMateColors.danger.withValues(alpha: 0.18)
        : mine
        ? Theme.of(context).colorScheme.primaryContainer
        : Theme.of(context).colorScheme.surfaceContainerHighest;
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 4),
      child: Row(
        mainAxisAlignment: mine
            ? MainAxisAlignment.end
            : MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.end,
        children: [
          if (!mine) ...[
            _avatar({
              'name': message['senderName'],
              'avatarUrl': message['senderAvatarUrl'],
            }),
            const SizedBox(width: 8),
          ],
          Flexible(
            child: Container(
              padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
              decoration: BoxDecoration(
                color: bubbleColor,
                borderRadius: BorderRadius.only(
                  topLeft: const Radius.circular(18),
                  topRight: const Radius.circular(18),
                  bottomLeft: Radius.circular(mine ? 18 : 4),
                  bottomRight: Radius.circular(mine ? 4 : 18),
                ),
              ),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  if (!mine)
                    Text(
                      message['senderName'] as String? ?? '',
                      style: TextStyle(
                        fontSize: 12,
                        fontWeight: FontWeight.w700,
                        color: Theme.of(context).colorScheme.primary,
                      ),
                    ),
                  if (!deleted && message['replyTo'] != null)
                    Text(
                      '↪ ${message['replyTo']['senderName']} · ${message['replyTo']['preview']}',
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                      style: Theme.of(context).textTheme.bodySmall,
                    ),
                  DefaultTextStyle.merge(
                    style: TextStyle(
                      color: mine && !highlight
                          ? Theme.of(context).colorScheme.onPrimaryContainer
                          : null,
                    ),
                    child: content,
                  ),
                  if (time != null)
                    Text(
                      formatClock(time),
                      style: TextStyle(
                        fontSize: 11,
                        color: Theme.of(context).colorScheme.onSurfaceVariant,
                      ),
                    ),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}

ImageProvider _thumbnail(ImageProvider image) =>
    ResizeImage(image, width: 600, height: 480, policy: ResizeImagePolicy.fit);

/// Each message has one immutable attachment. Polls can rotate its signed URL.
/// Keep the decoded thumbnail and use the latest URL for fullscreen and retries.
class _ChatPhoto extends StatefulWidget {
  const _ChatPhoto({required this.url, required this.preview});
  final String? url;
  final ImageProvider? preview;

  @override
  State<_ChatPhoto> createState() => _ChatPhotoState();
}

class _ChatPhotoState extends State<_ChatPhoto> {
  late ImageProvider? thumbnail = widget.preview ?? _remote();
  int attempt = 0;

  ImageProvider? _remote() {
    final url = widget.url;
    return url == null ? null : _thumbnail(NetworkImage(url));
  }

  @override
  void didUpdateWidget(_ChatPhoto old) {
    super.didUpdateWidget(old);
    // A realtime echo can precede the upload acknowledgement.
    if (widget.preview != null && widget.preview != old.preview) {
      thumbnail = widget.preview;
    }
    thumbnail ??= _remote();
  }

  @override
  Widget build(BuildContext context) {
    final url = widget.url;
    return ClipRRect(
      borderRadius: BorderRadius.circular(12),
      child: ColoredBox(
        color: Theme.of(context).colorScheme.surfaceContainerHigh,
        child: SizedBox(
          width: 200,
          height: 160,
          child: thumbnail == null
              ? const Center(child: Icon(Icons.image_not_supported_outlined))
              : GestureDetector(
                  onTap: url == null ? null : () => _viewPhotos(context, [url]),
                  child: Image(
                    key: ValueKey(attempt),
                    image: thumbnail!,
                    fit: BoxFit.cover,
                    gaplessPlayback: true,
                    semanticLabel: 'Ảnh trong nhóm',
                    frameBuilder: (_, child, frame, _) => frame != null
                        ? child
                        : const Center(
                            child: Icon(Icons.photo_outlined, size: 32),
                          ),
                    errorBuilder: (_, _, _) => Center(
                      child: TextButton.icon(
                        onPressed: url == null
                            ? null
                            : () => setState(() {
                                thumbnail = _remote();
                                attempt++;
                              }),
                        icon: const Icon(Icons.refresh),
                        label: const Text('Tải lại ảnh'),
                      ),
                    ),
                  ),
                ),
        ),
      ),
    );
  }
}
