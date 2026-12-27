part of '../main.dart';

typedef _Json = Map<String, dynamic>;

List<_Json> _rows(dynamic value) => (value as List? ?? []).cast<_Json>();
String _joined(Iterable<dynamic> parts, [String separator = ' · ']) => parts
    .where((v) => v != null && v.toString().trim().isNotEmpty)
    .join(separator);
List<String> _tags(String value) => value
    .split(',')
    .map((s) => s.trim())
    .where((s) => s.isNotEmpty)
    .toSet()
    .toList();
String _query(String path, _Json params) {
  final query = Uri(
    queryParameters: {
      for (final entry in params.entries)
        if (entry.value != null && entry.value.toString().trim().isNotEmpty)
          entry.key: entry.value.toString().trim(),
    },
  ).query;
  return query.isEmpty ? path : '$path?$query';
}

Future<void> _open(BuildContext context, Widget page) =>
    Navigator.of(context).push<void>(MaterialPageRoute(builder: (_) => page));
void _notice(BuildContext context, Object message) {
  if (context.mounted) {
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(
        SnackBar(
          content: Text(
            message is RoadMateApiException ? message.message : '$message',
          ),
        ),
      );
  }
}

Future<bool> _confirm(
  BuildContext context,
  String title,
  String action, {
  String? detail,
}) async =>
    await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text(title),
        content: detail == null ? null : Text(detail),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Huỷ'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(ctx, true),
            child: Text(action),
          ),
        ],
      ),
    ) ??
    false;

Widget _choice(
  String label,
  String? value,
  Map<String, String> options,
  ValueChanged<String> change,
) => DropdownButtonFormField<String>(
  decoration: InputDecoration(labelText: label),
  isExpanded: true,
  initialValue: options.containsKey(value) ? value : null,
  items: [
    for (final e in options.entries)
      DropdownMenuItem(
        value: e.key,
        child: Text(e.value, overflow: TextOverflow.ellipsis),
      ),
  ],
  onChanged: (v) {
    if (v != null) change(v);
  },
);

Widget _field(
  String label,
  dynamic initial,
  ValueChanged<String> change, {
  int lines = 1,
  bool number = false,
}) => TextFormField(
  initialValue: initial?.toString(),
  decoration: InputDecoration(labelText: label),
  maxLines: lines,
  keyboardType: number
      ? const TextInputType.numberWithOptions(decimal: true)
      : null,
  onChanged: (v) => change(v.trim()),
);

/// Keep drafts open on validation or network errors and prevent duplicate submits.
Future<bool> _editor(
  BuildContext context,
  String title,
  List<Widget> Function(StateSetter update) fields,
  Future<void> Function() save, {
  String action = 'Lưu',
}) async {
  bool busy = false;
  String? error;
  return await showDialog<bool>(
        context: context,
        barrierDismissible: false,
        builder: (ctx) => StatefulBuilder(
          builder: (ctx, update) => PopScope(
            canPop: !busy,
            child: AlertDialog(
              title: Text(title),
              scrollable: true,
              content: SizedBox(
                width: 440,
                child: AbsorbPointer(
                  absorbing: busy,
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      for (final child in fields(update))
                        Padding(
                          padding: const EdgeInsets.symmetric(vertical: 6),
                          child: child,
                        ),
                      if (error != null)
                        Text(
                          error!,
                          style: TextStyle(
                            color: Theme.of(ctx).colorScheme.error,
                          ),
                        ),
                      if (busy) const LinearProgressIndicator(),
                    ],
                  ),
                ),
              ),
              actions: [
                TextButton(
                  onPressed: busy ? null : () => Navigator.pop(ctx),
                  child: const Text('Huỷ'),
                ),
                FilledButton(
                  onPressed: busy
                      ? null
                      : () async {
                          update(() {
                            busy = true;
                            error = null;
                          });
                          try {
                            await save();
                            if (ctx.mounted) Navigator.pop(ctx, true);
                          } catch (e) {
                            if (ctx.mounted) {
                              update(() {
                                busy = false;
                                error = e is RoadMateApiException
                                    ? e.message
                                    : '$e';
                              });
                            }
                          }
                        },
                  child: Text(action),
                ),
              ],
            ),
          ),
        ),
      ) ??
      false;
}

class _Remote<T> extends StatefulWidget {
  const _Remote(this.load, this.builder, {super.key});
  final Future<T> Function() load;
  final Widget Function(T, VoidCallback) builder;
  @override
  State<_Remote<T>> createState() => _RemoteState<T>();
}

class _RemoteState<T> extends State<_Remote<T>> {
  late Future<T> data = widget.load();
  void refresh() {
    if (mounted) {
      final next = widget.load();
      setState(() {
        data = next;
      });
    }
  }

  @override
  Widget build(BuildContext context) => FutureBuilder<T>(
    future: data,
    builder: (context, s) {
      if (s.connectionState != ConnectionState.done) {
        return const Center(child: CircularProgressIndicator());
      }
      if (s.hasError) {
        return Center(
          child: SingleChildScrollView(
            child: Column(
              children: [
                ErrorBanner('${s.error}'),
                TextButton(onPressed: refresh, child: const Text('Thử lại')),
              ],
            ),
          ),
        );
      }
      return widget.builder(s.requireData, refresh);
    },
  );
}

class _PagedList extends StatefulWidget {
  const _PagedList(
    this.api,
    this.path,
    this.item, {
    this.params = const {},
    this.include,
    this.automatic = false,
    this.controller,
    this.inline = false,
    this.header,
    this.empty = 'Chưa có nội dung',
    super.key,
  });
  final RoadMateApi api;
  final String path, empty;
  final bool automatic, inline;
  final Widget Function(List<_Json>)? header;
  final ScrollController? controller;
  final _Json params;
  final bool Function(_Json)? include;
  final Widget Function(_Json, VoidCallback) item;
  @override
  State<_PagedList> createState() => _PagedListState();
}

class _PagedListState extends State<_PagedList> {
  final items = <_Json>[];
  String? cursor;
  bool busy = false, more = true;
  Object? error;
  int version = 0;
  @override
  void initState() {
    super.initState();
    widget.api._socialChange.addListener(_reflect);
    _load();
  }

  void _reflect() {
    final change = widget.api._socialChange.value;
    if (change == null) return;
    final saved = widget.path == '/me/bookmarks';
    if ((change.containsKey('visibility') &&
            (saved ||
                widget.path == '/feed/trips' ||
                widget.path.startsWith('/users/'))) ||
        (saved && change['isBookmarkedByMe'] == true)) {
      unawaited(reload());
      return;
    }
    final i = items.indexWhere(
      (row) => row['id'] == change['id'] && row.containsKey('owner'),
    );
    if (i < 0) return;
    setState(() {
      items[i].addAll(change);
      if (saved && change['isBookmarkedByMe'] == false) {
        items.removeAt(i);
      }
    });
  }

  @override
  void dispose() {
    widget.api._socialChange.removeListener(_reflect);
    super.dispose();
  }

  @override
  void didUpdateWidget(_PagedList old) {
    super.didUpdateWidget(old);
    if (widget.api != old.api) {
      old.api._socialChange.removeListener(_reflect);
      widget.api._socialChange.addListener(_reflect);
      reload();
      return;
    }
    if (_query(old.path, old.params) != _query(widget.path, widget.params)) {
      reload();
    }
  }

  Future<void> reload() => _load(reset: true);
  Future<void> _load({bool reset = false}) async {
    if (!mounted || (!reset && (busy || !more))) return;
    final id = ++version;
    setState(() {
      if (reset) {
        cursor = null;
        items.clear();
        more = true;
      }
      busy = true;
      error = null;
    });
    try {
      final result = await widget.api._request(
        'GET',
        _query(widget.path, {...widget.params, 'limit': 20, 'cursor': cursor}),
      );
      if (!mounted || id != version) return;
      final page = _rows(result['items']);
      final next = result['nextCursor'] as String?;
      final seen = items.map((e) => e['id']).toSet();
      items.addAll(
        page.where(
          (e) => (widget.include?.call(e) ?? true) && seen.add(e['id']),
        ),
      );
      more = result['hasMore'] != false && next != null && next != cursor;
      cursor = next;
    } catch (e) {
      if (id == version) error = e;
    } finally {
      if (mounted && id == version) setState(() => busy = false);
    }
  }

  @override
  Widget build(
    BuildContext context,
  ) => NotificationListener<ScrollUpdateNotification>(
    onNotification: (notice) {
      if (widget.automatic &&
          notice.depth == 0 &&
          notice.metrics.extentAfter < 300 &&
          notice.metrics.axis == Axis.vertical &&
          (notice.scrollDelta ?? 0) > 0 &&
          error == null) {
        unawaited(_load());
      }
      return false;
    },
    child: RefreshIndicator(
      onRefresh: reload,
      child: ListView.builder(
        controller: widget.controller,
        shrinkWrap: widget.inline,
        physics: widget.inline
            ? const NeverScrollableScrollPhysics()
            : const AlwaysScrollableScrollPhysics(),
        padding: widget.inline
            ? EdgeInsets.zero
            : const EdgeInsets.fromLTRB(14, 8, 14, 24),
        itemCount: items.length + (widget.header == null ? 1 : 2),
        itemBuilder: (ctx, index) {
          if (widget.header != null && index == 0) return widget.header!(items);
          final i = widget.header == null ? index : index - 1;
          if (i < items.length) {
            final item = items[i];
            return KeyedSubtree(
              key: ValueKey(item['id'] ?? i),
              child: widget.item(item, reload),
            );
          }
          if (busy && widget.automatic && items.isEmpty) {
            return const _LoadingCards();
          }
          if (busy) {
            return const Padding(
              padding: EdgeInsets.all(24),
              child: Center(child: CircularProgressIndicator()),
            );
          }
          if (error != null) {
            return Column(
              children: [
                ErrorBanner('$error'),
                TextButton(onPressed: _load, child: const Text('Thử lại')),
              ],
            );
          }
          if (more) {
            return TextButton(onPressed: _load, child: const Text('Xem thêm'));
          }
          return items.isEmpty
              ? EmptyState(text: widget.empty)
              : const SizedBox.shrink();
        },
      ),
    ),
  );
}
