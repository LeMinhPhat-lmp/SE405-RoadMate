part of '../../main.dart';

Future<bool> _showComments(
  BuildContext context,
  RoadMateApi api,
  _Json trip,
) async {
  var changed = false;
  await showModalBottomSheet<void>(
    context: context,
    isScrollControlled: true,
    useSafeArea: true,
    builder: (ctx) => Padding(
      padding: EdgeInsets.only(bottom: MediaQuery.viewInsetsOf(ctx).bottom),
      child: DraggableScrollableSheet(
        expand: false,
        minChildSize: .45,
        initialChildSize: .85,
        maxChildSize: 1,
        builder: (_, scroll) =>
            _Comments(api, trip, scroll, () => changed = true),
      ),
    ),
  );
  return changed;
}

class _Comments extends StatefulWidget {
  const _Comments(this.api, this.trip, this.scroll, this.changed);
  final RoadMateApi api;
  final _Json trip;
  final ScrollController scroll;
  final VoidCallback changed;
  @override
  State<_Comments> createState() => _CommentsState();
}

class _CommentsState extends State<_Comments> {
  final input = TextEditingController();
  final focus = FocusNode();
  final expanded = <String>{};
  final versions = <String?, int>{};
  String get path => '/public/trips/${widget.trip['id']}/comments';
  _Json? replying;
  String? error;
  bool busy = false;
  @override
  void dispose() {
    input.dispose();
    focus.dispose();
    super.dispose();
  }

  Future<void> _mutate({_Json? deleting}) async {
    final text = input.text.trim();
    if (busy || (deleting == null && text.isEmpty)) return;
    final parent = deleting == null
        ? (replying?['id'])
        : deleting['parentCommentId'];
    final changed = widget.changed;
    setState(() {
      busy = true;
      error = null;
    });
    try {
      if (deleting == null) {
        await widget.api._request(
          'POST',
          path,
          body: {'content': text, 'parentCommentId': parent},
        );
      } else {
        if (!await _confirm(context, 'Xoá bình luận?', 'Xoá') || !mounted) {
          return;
        }
        await widget.api._request('DELETE', "$path/${deleting['id']}");
      }
      changed();
      if (!mounted) return;
      setState(() {
        if (deleting == null) {
          input.clear();
          replying = null;
          if (parent != null) expanded.add(parent);
        } else if (replying?['id'] == deleting['id']) {
          replying = null;
        }
        versions[parent] = (versions[parent] ?? 0) + 1;
      });
    } catch (e) {
      if (mounted) setState(() => error = '$e');
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Widget _thread(_Json me, [String? parent]) => _PagedList(
    widget.api,
    path,
    (item, _) {
      final author = item['author'];
      final id = item['id'] as String;
      return Padding(
        padding: const EdgeInsets.symmetric(vertical: 8),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            if (parent == null) ...[_avatar(author), const SizedBox(width: 10)],
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Wrap(
                    spacing: 8,
                    crossAxisAlignment: WrapCrossAlignment.center,
                    children: [
                      Text(
                        author['name'],
                        style: const TextStyle(fontWeight: FontWeight.w800),
                      ),
                      Text(
                        _elapsed(item['createdAt']),
                        style: Theme.of(context).textTheme.bodySmall,
                      ),
                    ],
                  ),
                  Text(item['content']),
                  Wrap(
                    crossAxisAlignment: WrapCrossAlignment.center,
                    children: [
                      if (parent == null) ...[
                        TextButton(
                          onPressed: busy
                              ? null
                              : () {
                                  setState(() => replying = item);
                                  focus.requestFocus();
                                },
                          child: const Text('Trả lời'),
                        ),
                        TextButton(
                          onPressed: () => setState(() {
                            if (!expanded.add(id)) expanded.remove(id);
                          }),
                          child: Text(
                            expanded.contains(id)
                                ? 'Ẩn phản hồi'
                                : 'Xem phản hồi',
                          ),
                        ),
                      ],
                      if (me['id'] == author['id'] ||
                          me['id'] == widget.trip['owner']['id'])
                        IconButton(
                          tooltip: 'Xoá bình luận',
                          onPressed: busy
                              ? null
                              : () => _mutate(deleting: item),
                          icon: const Icon(Icons.delete_outline, size: 18),
                        ),
                    ],
                  ),
                  if (parent == null && expanded.contains(id)) _thread(me, id),
                ],
              ),
            ),
          ],
        ),
      );
    },
    key: ValueKey('$parent-${versions[parent]}'),
    controller: parent == null ? widget.scroll : null,
    params: {'parentId': parent},
    inline: parent != null,
    empty: parent == null
        ? 'Hãy là người đầu tiên bình luận.'
        : 'Chưa có phản hồi.',
  );

  @override
  Widget build(BuildContext context) => _Remote<_Json>(
    widget.api.getMe,
    (me, _) => SafeArea(
      top: false,
      child: Column(
        children: [
          Row(
            children: [
              const SizedBox(width: 48),
              Expanded(
                child: Text(
                  'Bình luận',
                  textAlign: TextAlign.center,
                  style: Theme.of(context).textTheme.titleMedium,
                ),
              ),
              IconButton(
                onPressed: () => Navigator.pop(context),
                icon: const Icon(Icons.close),
                tooltip: 'Đóng',
              ),
            ],
          ),
          const Divider(height: 1),
          Expanded(child: _thread(me)),
          if (replying != null)
            Row(
              children: [
                const SizedBox(width: 16),
                Expanded(
                  child: Text(
                    "Trả lời ${replying!['author']['name']}",
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                  ),
                ),
                IconButton(
                  onPressed: busy
                      ? null
                      : () => setState(() => replying = null),
                  icon: const Icon(Icons.close),
                ),
              ],
            ),
          if (error != null)
            Text(
              error!,
              maxLines: 2,
              style: TextStyle(color: Theme.of(context).colorScheme.error),
            ),
          Padding(
            padding: const EdgeInsets.all(12),
            child: Row(
              children: [
                Expanded(
                  child: TextField(
                    controller: input,
                    focusNode: focus,
                    readOnly: busy,
                    minLines: 1,
                    maxLines: 3,
                    decoration: const InputDecoration(
                      hintText: 'Viết bình luận…',
                      isDense: true,
                    ),
                  ),
                ),
                const SizedBox(width: 8),
                IconButton.filled(
                  tooltip: 'Gửi',
                  onPressed: busy ? null : () => _mutate(),
                  icon: const Icon(Icons.send_rounded),
                ),
              ],
            ),
          ),
        ],
      ),
    ),
  );
}
