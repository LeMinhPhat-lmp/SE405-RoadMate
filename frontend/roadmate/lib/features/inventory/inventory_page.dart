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
        _choice('Danh mục', kind, _categories, (v) => kind = v),
        _field('Số lượng', quantity, (v) => quantity = v, number: true),
        _field('Đơn vị', unit, (v) => unit = v),
        if (shared && leader)
          _choice('Người phụ trách', assigned, {
            '': 'Chưa phân công',
            ...members,
          }, (v) => assigned = v),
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
            _choice('Mẫu', key, {
              for (final t in options) t['key']: t['name'],
            }, (v) => update(() => key = v)),
            for (final t in options.where((e) => e['key'] == key)) ...[
              Text(t['description']),
              Text(_joined(_rows(t['items']).map((e) => e['name']), ', ')),
            ],
          ] else ...[
            _choice('Danh mục', kind, _categories, (v) => kind = v),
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
            Text(
              '${summary['readinessPercent']}% sẵn sàng',
              style: Theme.of(context).textTheme.headlineSmall,
            ),
            const SizedBox(height: 8),
            LinearProgressIndicator(
              value: summary['readinessPercent'] / 100,
              minHeight: 8,
              borderRadius: BorderRadius.circular(8),
            ),
            const SizedBox(height: 8),
            Text(
              'Tổng cộng ${summary['packedCount']}/${summary['totalCount']} đã xếp · Thiếu ${summary['essentialMissingCount']} món thiết yếu',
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
            Wrap(
              spacing: 8,
              runSpacing: 6,
              children: [
                FilledButton.icon(
                  onPressed: () => edit(null, data, members, leader, refresh),
                  icon: const Icon(Icons.add),
                  label: const Text('Thêm đồ'),
                ),
                if (widget.tripId != null) ...[
                  OutlinedButton(
                    onPressed: () => batch(true, refresh),
                    child: const Text('Dùng mẫu'),
                  ),
                  OutlinedButton(
                    onPressed: () => batch(false, refresh),
                    child: const Text('Thêm nhiều'),
                  ),
                ],
              ],
            ),
            ExpansionTile(
              title: Text(
                'Bộ lọc${status + category + (shared ? assignee : '') == '' ? '' : ' •'}',
              ),
              children: [
                _choice('Trạng thái', status, {
                  '': 'Tất cả',
                  ..._states,
                }, (v) => setState(() => status = v)),
                _choice('Danh mục', category, {
                  '': 'Tất cả',
                  ..._categories,
                }, (v) => setState(() => category = v)),
                if (shared)
                  _choice('Người phụ trách', assignee, {
                    '': 'Tất cả',
                    '-': 'Chưa phân công',
                    ...members,
                  }, (v) => setState(() => assignee = v)),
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
                      title: Text(
                        '${e['isEssential'] == true ? '★ ' : ''}${e['name']} × ${e['quantity']} ${e['unit'] ?? ''}',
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
