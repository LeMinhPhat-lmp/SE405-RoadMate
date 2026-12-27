part of '../../main.dart';

const _categories = {
  'bike_tools': 'Dụng cụ xe',
  'rain_weather': 'Chống mưa, nắng',
  'medical': 'Y tế',
  'camping': 'Cắm trại',
  'electronics': 'Điện tử',
  'documents': 'Giấy tờ',
  'clothing': 'Trang phục',
  'food_water': 'Đồ ăn, nước uống',
  'other': 'Khác',
};
const _states = {
  'needed': 'Cần chuẩn bị',
  'packed': 'Đã xếp',
  'missing': 'Còn thiếu',
  'used': 'Đã dùng',
};

class InventoryPage extends StatefulWidget {
  const InventoryPage({required this.api, this.tripId, this.groupId, super.key})
    : assert((tripId == null) != (groupId == null));
  final RoadMateApi api;
  final String? tripId, groupId;
  @override
  State<InventoryPage> createState() => _InventoryPageState();
}

class _InventoryPageState extends State<InventoryPage> {
  late bool shared = widget.groupId != null;
  String status = '', category = '', assignee = '';
  bool busy = false;
  RoadMateApi get api => widget.api;
  String get path => widget.groupId == null
      ? '/trips/${widget.tripId}/inventory'
      : '/groups/${widget.groupId}/inventory';

  Future<_Json> load() async {
    final data = await api._request('GET', path) as _Json;
    if (data['groupId'] != null) {
      data['group'] = await api.getGroup(data['groupId']);
      data['me'] = (await api.getMe())['id'];
    }
    return data;
  }

  Future<void> change(
    String method,
    String url,
    VoidCallback refresh, [
    _Json? body,
  ]) async {
    if (busy) return;
    setState(() => busy = true);
    try {
      await api._request(method, url, body: body);
      refresh();
    } catch (e) {
      if (mounted) _notice(context, e);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> edit(
    _Json? item,
    _Json data,
    Map<String, String> members,
    bool leader,
    VoidCallback refresh,
  ) async {
    var name = item?['name'] ?? '',
        notes = item?['notes'] ?? '',
        unit = item?['unit'] ?? '';
    var quantity = '${item?['quantity'] ?? 1}',
        order = '${item?['sortOrder'] ?? 0}';
    var kind = item?['category'] ?? (category.isEmpty ? 'other' : category);
    var assigned = item?['assignedToUserId'] ?? '';
    var essential = item?['isEssential'] == true;
    final ok = await _editor(
      context,
      item == null ? 'Thêm vật dụng' : 'Sửa vật dụng',
      (update) => [
        _field('Tên vật dụng', name, (v) => name = v),
        _InventoryPicker(
          'Danh mục',
          kind,
          _categories,
          (v) => update(() => kind = v),
        ),
        _field('Số lượng', quantity, (v) => quantity = v, number: true),
        _field('Đơn vị', unit, (v) => unit = v),
        if (shared && leader)
          _InventoryPicker(
            'Người phụ trách',
            assigned,
            {'': 'Chưa phân công', ...members},
            (v) => update(() => assigned = v),
            fallbackIcon: Icons.person_outline,
          ),
        SwitchListTile(
          contentPadding: EdgeInsets.zero,
          title: const Text('Thiết yếu'),
          value: essential,
          onChanged: (v) => update(() => essential = v),
        ),
        _field('Ghi chú', notes, (v) => notes = v, lines: 2),
        _field('Thứ tự', order, (v) => order = v, number: true),
      ],
      () async {
        if (name.trim().isEmpty ||
            (int.tryParse(quantity) ?? 0) < 1 ||
            int.tryParse(order) == null) {
          throw 'Kiểm tra tên, số lượng và thứ tự.';
        }
        await api._request(
          item == null ? 'POST' : 'PATCH',
          item != null
              ? '/inventory/${item['id']}'
              : shared
              ? '/groups/${data['groupId']}/inventory'
              : path,
          body: {
            'name': name,
            'category': kind,
            'quantity': int.parse(quantity),
            'unit': unit,
            'notes': notes,
            'isEssential': essential,
            'sortOrder': int.parse(order),
            if (shared && leader && assigned != '')
              'assignedToUserId': assigned,
            if (shared &&
                leader &&
                assigned == '' &&
                item?['assignedToUserId'] != null)
              'clearAssignee': true,
          },
        );
      },
    );
    if (ok) refresh();
  }

  Future<void> batch(bool template, VoidCallback refresh) async {
    try {
      final options = template
          ? _rows(await api._request('GET', '/inventory/templates'))
          : <_Json>[];
      if (!mounted) return;
      if (template && options.isEmpty) {
        _notice(context, 'Chưa có mẫu');
        return;
      }
      String key = template ? options.first['key'] : '',
          names = '',
          kind = category.isEmpty ? 'other' : category;
      late _Json result;
      final ok = await _editor(
        context,
        template ? 'Dùng danh sách mẫu' : 'Thêm nhiều vật dụng',
        (update) => [
          Text(
            shared ? 'Thêm vào đồ chung của nhóm' : 'Thêm vào hành lý cá nhân',
          ),
          if (template) ...[
            _InventoryPicker('Mẫu', key, {
              for (final t in options) t['key']: t['name'],
            }, (v) => update(() => key = v)),
            for (final t in options.where((e) => e['key'] == key)) ...[
              Text(t['description']),
              for (final item in _rows(t['items']))
                Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Icon(
                      _inventoryIcons[item['category']] ??
                          Icons.category_outlined,
                      size: 20,
                      color: Theme.of(context).colorScheme.primary,
                    ),
                    const SizedBox(width: 12),
                    Expanded(child: Text(item['name'])),
                    const SizedBox(width: 8),
                    Text('× ${item['quantity'] ?? 1}'),
                  ],
                ),
            ],
          ] else ...[
            _InventoryPicker(
              'Danh mục',
              kind,
              _categories,
              (v) => update(() => kind = v),
            ),
            _field('Mỗi dòng một vật dụng', names, (v) => names = v, lines: 5),
          ],
        ],
        () async {
          final entries = names
              .split('\n')
              .map((s) => s.trim())
              .where((s) => s.isNotEmpty)
              .toSet();
          if (!template && entries.isEmpty) throw 'Nhập ít nhất một vật dụng.';
          result = await api._request(
            'POST',
            '$path/${template ? 'apply-template' : 'bulk'}',
            body: {
              'scope': shared ? 'shared' : 'personal',
              if (template)
                'templateKey': key
              else
                'items': [
                  for (final name in entries)
                    {'name': name, 'category': kind, 'quantity': 1},
                ],
            },
          );
        },
        action: 'Thêm',
      );
      if (ok && mounted) {
        refresh();
        _notice(
          context,
          'Đã thêm ${result['addedCount']} · Bỏ qua ${result['skippedDuplicateCount']} mục trùng',
        );
      }
    } catch (e) {
      if (mounted) _notice(context, e);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: Text(
        widget.groupId == null ? 'Hành lý chuyến đi' : 'Đồ chung của nhóm',
      ),
    ),
    body: _Remote<_Json>(load, (data, refresh) {
      final group = data['group'] as _Json?;
      final me = data['me'];
      final leader = group != null && group['leaderId'] == me;
      final members = <String, String>{
        for (final m in _rows(group?['members'])) m['userId']: m['name'],
      };
      final summary = data['summary'];
      if (group == null) shared = false;
      final list =
          _rows(data['items'] ?? data[shared ? 'sharedItems' : 'personalItems'])
              .where(
                (e) =>
                    (status.isEmpty || e['status'] == status) &&
                    (category.isEmpty || e['category'] == category) &&
                    (!shared ||
                        assignee.isEmpty ||
                        (e['assignedToUserId'] ?? '-') == assignee),
              )
              .toList();
      return RefreshIndicator(
        onRefresh: () async => refresh(),
        child: ListView(
          padding: const EdgeInsets.all(16),
          physics: const AlwaysScrollableScrollPhysics(),
          children: [
            Container(
              decoration: BoxDecoration(
                color: const Color(0xff074b42),
                borderRadius: BorderRadius.circular(20),
              ),
              padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 20),
              child: Row(
                children: [
                  SizedBox.square(
                    dimension: 60,
                    child: Stack(
                      alignment: Alignment.center,
                      children: [
                        Positioned.fill(
                          child: CircularProgressIndicator(
                            value: summary['readinessPercent'] / 100,
                            strokeCap: StrokeCap.round,
                            strokeWidth: 5,
                            color: const Color(0xffbef1a2),
                            backgroundColor: Colors.white24,
                          ),
                        ),
                        Icon(
                          summary['readinessPercent'] == 100
                              ? Icons.done_rounded
                              : Icons.backpack_outlined,
                          color: Colors.white,
                          size: 28,
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(width: 18),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          '${summary['readinessPercent']}% sẵn sàng',
                          style: const TextStyle(
                            fontSize: 21,
                            color: Colors.white,
                            fontWeight: FontWeight.w800,
                          ),
                        ),
                        const SizedBox(height: 3),
                        Text(
                          'Đã xếp ${summary['packedCount']}/${summary['totalCount']} món',
                          style: const TextStyle(color: Colors.white),
                        ),
                        if (summary['essentialMissingCount'] > 0)
                          Text(
                            'Thiếu ${summary['essentialMissingCount']} món thiết yếu',
                            style: const TextStyle(
                              color: Color(0xffffdc91),
                              fontWeight: FontWeight.w600,
                            ),
                          ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
            if (widget.tripId != null && group != null) ...[
              const SizedBox(height: 16),
              SegmentedButton<bool>(
                segments: const [
                  ButtonSegment(value: false, label: Text('Cá nhân')),
                  ButtonSegment(value: true, label: Text('Cả nhóm')),
                ],
                selected: {shared},
                onSelectionChanged: (v) => setState(() => shared = v.first),
              ),
            ],
            const SizedBox(height: 16),
            Row(
              children: [
                Expanded(
                  child: FilledButton.icon(
                    style: FilledButton.styleFrom(
                      padding: const EdgeInsets.symmetric(horizontal: 6),
                    ),
                    onPressed: () => edit(null, data, members, leader, refresh),
                    icon: const Icon(Icons.add, size: 19),
                    label: const Text('Thêm đồ', textAlign: TextAlign.center),
                  ),
                ),
                if (widget.tripId != null) ...[
                  const SizedBox(width: 8),
                  Expanded(
                    child: OutlinedButton(
                      style: OutlinedButton.styleFrom(
                        padding: const EdgeInsets.symmetric(horizontal: 6),
                      ),
                      onPressed: () => batch(true, refresh),
                      child: const Text(
                        'Dùng mẫu',
                        textAlign: TextAlign.center,
                      ),
                    ),
                  ),
                  const SizedBox(width: 8),
                  IconButton.filledTonal(
                    tooltip: 'Thêm nhiều',
                    onPressed: () => batch(false, refresh),
                    icon: const Icon(Icons.playlist_add),
                    style: IconButton.styleFrom(
                      minimumSize: const Size.square(48),
                    ),
                  ),
                ],
              ],
            ),
            ExpansionTile(
              tilePadding: const EdgeInsets.symmetric(
                horizontal: 4,
                vertical: 4,
              ),
              leading: const Icon(Icons.tune, size: 20),
              shape: const Border(),
              childrenPadding: const EdgeInsets.only(top: 8, bottom: 20),
              title: Text('Bộ lọc · ${list.length} món'),
              trailing:
                  status.isNotEmpty ||
                      category.isNotEmpty ||
                      (shared && assignee.isNotEmpty)
                  ? TextButton(
                      onPressed: () => setState(() {
                        status = '';
                        category = '';
                        assignee = '';
                      }),
                      child: const Text('Xoá bộ lọc'),
                    )
                  : null,
              children: [
                _InventoryPicker('Trạng thái', status, {
                  '': 'Tất cả',
                  ..._states,
                }, (v) => setState(() => status = v)),
                const SizedBox(height: 18),
                _InventoryPicker('Danh mục', category, {
                  '': 'Tất cả',
                  ..._categories,
                }, (v) => setState(() => category = v)),
                if (shared) const SizedBox(height: 18),
                if (shared)
                  _InventoryPicker(
                    'Người phụ trách',
                    assignee,
                    {'': 'Tất cả', '-': 'Chưa phân công', ...members},
                    (v) => setState(() => assignee = v),
                    fallbackIcon: Icons.person_outline,
                  ),
              ],
            ),
            if (busy) const LinearProgressIndicator(),
            if (list.isEmpty)
              const EmptyState(text: 'Chưa có vật dụng phù hợp.'),
            for (final e in list)
              Builder(
                builder: (context) {
                  final url = '/inventory/${e['id']}';
                  final owner = !shared || leader || e['ownerUserId'] == me;
                  final canCheck = owner || e['assignedToUserId'] == me;
                  final packed =
                      e['status'] == 'packed' || e['status'] == 'used';
                  return Card(
                    child: ListTile(
                      leading: Checkbox(
                        value: packed,
                        onChanged: canCheck && !busy
                            ? (v) => change('PATCH', url, refresh, {
                                'status': v! ? 'packed' : 'needed',
                              })
                            : null,
                      ),
                      contentPadding: const EdgeInsets.symmetric(
                        horizontal: 6,
                        vertical: 4,
                      ),
                      horizontalTitleGap: 8,
                      title: Row(
                        children: [
                          if (e['isEssential'] == true)
                            Padding(
                              padding: const EdgeInsets.only(right: 5),
                              child: Tooltip(
                                message: 'Thiết yếu',
                                child: Icon(
                                  Icons.star_rounded,
                                  size: 18,
                                  color: RoadMateColors.warningText(context),
                                ),
                              ),
                            ),
                          Flexible(
                            child: Text(
                              '${e['name']} × ${e['quantity']} ${e['unit'] ?? ''}'
                                  .trim(),
                              style: TextStyle(
                                fontWeight: FontWeight.w700,
                                color: packed
                                    ? Theme.of(context).colorScheme.primary
                                    : null,
                              ),
                            ),
                          ),
                        ],
                      ),
                      subtitle: Text(
                        _joined([
                          _categories[e['category']],
                          _states[e['status']],
                          if (shared)
                            members[e['assignedToUserId']] ??
                                e['assignedToName'] ??
                                'Chưa phân công',
                          e['notes'],
                        ]),
                      ),
                      trailing: !canCheck && e['assignedToUserId'] != null
                          ? null
                          : PopupMenuButton<String>(
                              onSelected: (v) async {
                                if (v == 'edit') {
                                  await edit(e, data, members, leader, refresh);
                                } else if (v == 'delete') {
                                  if (await _confirm(
                                    context,
                                    'Xoá ${e['name']}?',
                                    'Xoá',
                                  )) {
                                    await change('DELETE', url, refresh);
                                  }
                                } else if (v == 'claim') {
                                  await change('POST', '$url/claim', refresh);
                                } else {
                                  await change('PATCH', url, refresh, {
                                    'status': v,
                                  });
                                }
                              },
                              itemBuilder: (_) => [
                                if (shared && e['assignedToUserId'] == null)
                                  const PopupMenuItem(
                                    value: 'claim',
                                    child: Text('Nhận mang'),
                                  ),
                                if (canCheck)
                                  for (final s in _states.entries)
                                    PopupMenuItem(
                                      value: s.key,
                                      child: Text(s.value),
                                    ),
                                if (owner) ...[
                                  const PopupMenuItem(
                                    value: 'edit',
                                    child: Text('Sửa / phân công'),
                                  ),
                                  const PopupMenuItem(
                                    value: 'delete',
                                    child: Text('Xoá'),
                                  ),
                                ],
                              ],
                            ),
                    ),
                  );
                },
              ),
          ],
        ),
      );
    }),
  );
}

const _inventoryIcons = <String, IconData>{
  '': Icons.apps_rounded,
  'needed': Icons.check_box_outline_blank,
  'packed': Icons.check_box_outlined,
  'missing': Icons.error_outline,
  'used': Icons.done_all,
  'bike_tools': Icons.build_outlined,
  'rain_weather': Icons.umbrella_outlined,
  'medical': Icons.medical_services_outlined,
  'camping': Icons.forest_outlined,
  'electronics': Icons.devices_outlined,
  'documents': Icons.badge_outlined,
  'clothing': Icons.checkroom_outlined,
  'food_water': Icons.restaurant_outlined,
  'other': Icons.category_outlined,
};

class _InventoryPicker extends StatelessWidget {
  const _InventoryPicker(
    this.label,
    this.value,
    this.options,
    this.onChanged, {
    this.fallbackIcon = Icons.checklist_rounded,
  });
  final IconData fallbackIcon;
  final String label, value;
  final Map<String, String> options;
  final ValueChanged<String> onChanged;

  Future<void> _choose(BuildContext context) async {
    FocusScope.of(context).unfocus();
    final selection = await showModalBottomSheet<String>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      showDragHandle: true,
      builder: (ctx) {
        final theme = Theme.of(ctx);
        final colors = theme.colorScheme;
        return SafeArea(
          top: false,
          child: ConstrainedBox(
            constraints: BoxConstraints(
              maxHeight: MediaQuery.sizeOf(ctx).height * .76,
            ),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Padding(
                  padding: const EdgeInsets.fromLTRB(20, 0, 8, 8),
                  child: Row(
                    children: [
                      Expanded(
                        child: Text(label, style: theme.textTheme.titleLarge),
                      ),
                      IconButton(
                        tooltip: 'Đóng',
                        onPressed: () => Navigator.pop(ctx),
                        icon: const Icon(Icons.close),
                      ),
                    ],
                  ),
                ),
                Flexible(
                  child: ListView.separated(
                    shrinkWrap: true,
                    padding: const EdgeInsets.fromLTRB(16, 0, 16, 16),
                    itemCount: options.length,
                    separatorBuilder: (_, _) => const SizedBox(height: 8),
                    itemBuilder: (_, i) {
                      final key = options.keys.elementAt(i);
                      final selected = value == key;
                      return Material(
                        color: selected
                            ? colors.primaryContainer
                            : theme.scaffoldBackgroundColor,
                        borderRadius: BorderRadius.circular(16),
                        clipBehavior: Clip.antiAlias,
                        child: ListTile(
                          minTileHeight: 58,
                          minVerticalPadding: 14,
                          horizontalTitleGap: 14,
                          selected: selected,
                          selectedColor: colors.onPrimaryContainer,
                          leading: Icon(_inventoryIcons[key] ?? fallbackIcon),
                          title: Text(
                            options[key]!,
                            style: TextStyle(
                              fontWeight: selected
                                  ? FontWeight.w700
                                  : FontWeight.w500,
                              height: 1.35,
                            ),
                          ),
                          trailing: selected
                              ? const Icon(Icons.check_circle_rounded)
                              : null,
                          onTap: () => Navigator.pop(ctx, key),
                        ),
                      );
                    },
                  ),
                ),
              ],
            ),
          ),
        );
      },
    );
    if (selection != null && context.mounted) onChanged(selection);
  }

  @override
  Widget build(BuildContext context) => Semantics(
    button: true,
    child: InkWell(
      borderRadius: BorderRadius.circular(14),
      onTap: () => _choose(context),
      child: InputDecorator(
        decoration: InputDecoration(
          labelText: label,
          suffixIcon: const Icon(Icons.expand_more_rounded),
        ),
        child: Text(
          options[value] ?? value,
          style: Theme.of(context).textTheme.bodyLarge,
        ),
      ),
    ),
  );
}
