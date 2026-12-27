part of '../../main.dart';

String _departure(_Json group) {
  final date = parseTime(group['departAt']);
  return date == null
      ? 'Chưa chốt giờ'
      : '${formatClock(date)} · ${formatDate(date)}';
}

String _requirements(_Json g) => _joined([
  _pace[g['pace']],
  if (g['minBikeCc'] != null) 'Từ ${g['minBikeCc']} cc',
  'Còn ${g['slotsLeft']}/${g['maxMembers']} chỗ',
]);

class _GroupPost extends StatelessWidget {
  const _GroupPost(this.api, this.group, this.runtime, this.refresh);
  final RoadMateApi api;
  final _Json group;
  final TripRuntime? runtime;
  final VoidCallback refresh;
  @override
  Widget build(BuildContext context) => Card(
    clipBehavior: Clip.antiAlias,
    child: InkWell(
      onTap: () async {
        await _open(context, _PublicGroup(api, group['id'], runtime));
        refresh();
      },
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          _cover(group['coverMediaUrl']),
          ListTile(
            title: Text(
              group['name'],
              style: Theme.of(context).textTheme.titleLarge,
            ),
            subtitle: Text(
              _joined([
                _joined([group['originName'], group['destName']], ' → '),
                _departure(group),
                _requirements(group),
              ], '\n'),
            ),
            trailing: const Icon(Icons.chevron_right),
          ),
        ],
      ),
    ),
  );
}

class _PublicGroup extends StatelessWidget {
  const _PublicGroup(this.api, this.id, this.runtime);
  final RoadMateApi api;
  final String id;
  final TripRuntime? runtime;
  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Thông tin đoàn')),
    body: _Remote<_Json>(
      () async => await api._request('GET', '/groups/$id/public'),
      (g, refresh) {
        final route = g['routePreview'];
        final approval = g['requiresApproval'] == true;
        final member = g['callerJoinStatus'] == 'member';
        final pending = g['callerJoinStatus'] == 'pending';
        return ListView(
          padding: const EdgeInsets.all(16),
          children: [
            _cover(g['coverMediaUrl']),
            Text(g['name'], style: Theme.of(context).textTheme.headlineSmall),
            _rider(context, api, g['leader']),
            Text(
              _joined([route['originName'], route['destName']], ' → '),
              style: Theme.of(context).textTheme.titleMedium,
            ),
            if (route['distanceKm'] != null) Text(_distance(route)),
            if (route['plannedPolyline'] != null)
              _RoutePreview(route['plannedPolyline']),
            Text(_departure(g)),
            Text(_requirements(g)),
            _tagLine(g),
            if (g['description'] != null)
              Padding(
                padding: const EdgeInsets.symmetric(vertical: 12),
                child: Text(g['description']),
              ),
            if (member)
              FilledButton(
                onPressed: () => _open(
                  context,
                  GroupRoomPage(api: api, groupId: id, runtime: runtime),
                ),
                child: const Text('Mở phòng nhóm'),
              )
            else if (pending)
              OutlinedButton(
                onPressed: () async {
                  if (!await _confirm(
                    context,
                    'Rút yêu cầu tham gia?',
                    'Rút yêu cầu',
                  )) {
                    return;
                  }
                  try {
                    await api._request(
                      'DELETE',
                      '/groups/$id/join-requests/${g['callerPendingRequestId']}',
                    );
                    refresh();
                  } catch (e) {
                    if (context.mounted) _notice(context, e);
                  }
                },
                child: const Text('Rút yêu cầu'),
              )
            else
              FilledButton(
                onPressed: g['slotsLeft'] <= 0 || g['status'] != 'open'
                    ? null
                    : () async {
                        String message = '', bike = '';
                        final ok = await _editor(
                          context,
                          g['name'],
                          (_) => [
                            _field(
                              'Lời nhắn (tuỳ chọn)',
                              message,
                              (v) => message = v,
                              lines: 2,
                            ),
                            _field(
                              'Xe của bạn (tuỳ chọn)',
                              bike,
                              (v) => bike = v,
                            ),
                          ],
                          () async {
                            await api._request(
                              'POST',
                              '/groups/$id/join-requests',
                              body: {
                                if (message.isNotEmpty) 'message': message,
                                if (bike.isNotEmpty) 'bikeSnapshot': bike,
                              },
                            );
                          },
                          action: approval ? 'Gửi yêu cầu' : 'Tham gia',
                        );
                        if (ok) refresh();
                      },
                child: Text(approval ? 'Xin tham gia' : 'Tham gia ngay'),
              ),
          ],
        );
      },
    ),
  );
}

class _Requests extends StatelessWidget {
  const _Requests(this.api, {this.groupId});
  final RoadMateApi api;
  final String? groupId;
  static const labels = {
    'pending': 'Đang chờ',
    'rejected': 'Bị từ chối',
    'approved': 'Đã duyệt',
    'cancelled': 'Đã rút',
  };
  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: Text(groupId == null ? 'Yêu cầu của tôi' : 'Duyệt thành viên'),
    ),
    body: _Remote<List<_Json>>(
      () async => _rows(
        await api._request(
          'GET',
          groupId == null
              ? '/groups/join-requests/mine'
              : '/groups/$groupId/join-requests',
        ),
      ),
      (list, refresh) {
        return RefreshIndicator(
          onRefresh: () async => refresh(),
          child: ListView(
            padding: const EdgeInsets.all(16),
            physics: const AlwaysScrollableScrollPhysics(),
            children: [
              if (list.isEmpty) const EmptyState(text: 'Chưa có yêu cầu'),
              for (final entry in list)
                Card(
                  child: Padding(
                    padding: const EdgeInsets.all(14),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          entry['groupName'] ?? entry['applicantName'],
                          style: Theme.of(context).textTheme.titleMedium,
                        ),
                        Text(
                          _joined([
                            labels[entry['status']],
                            entry['groupDestName'],
                            entry['bikeSnapshot'] ??
                                entry['applicantVehicleType'],
                            entry['message'],
                            entry['rejectionReason'],
                          ]),
                        ),
                        if (entry['status'] == 'pending')
                          Wrap(
                            children: [
                              for (final action
                                  in (groupId == null
                                          ? {'cancel': 'Rút yêu cầu'}
                                          : {
                                              'approve': 'Duyệt',
                                              'reject': 'Từ chối',
                                            })
                                      .entries)
                                TextButton(
                                  onPressed: () async {
                                    String reason = '';
                                    final ok = await _editor(
                                      context,
                                      '${action.value}?',
                                      (_) => [
                                        Text(
                                          entry['groupName'] ??
                                              entry['applicantName'],
                                        ),
                                        if (action.key == 'reject')
                                          _field(
                                            'Lý do (tuỳ chọn)',
                                            reason,
                                            (v) => reason = v,
                                          ),
                                      ],
                                      () async {
                                        final url =
                                            '/groups/${entry['groupId']}/join-requests/${entry['id']}';
                                        if (groupId == null) {
                                          await api._request('DELETE', url);
                                        } else {
                                          await api._request(
                                            'POST',
                                            '$url/${action.key}',
                                            body: action.key == 'reject'
                                                ? {'reason': reason}
                                                : null,
                                          );
                                        }
                                      },
                                      action: action.value,
                                    );
                                    if (ok) refresh();
                                  },
                                  child: Text(action.value),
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
      },
    ),
  );
}

Future<void> _groupSettings(
  BuildContext context,
  RoadMateApi api,
  _Json group,
  VoidCallback refresh,
) async {
  String visibility = group['visibility'] ?? 'private',
      pace = group['pace'] ?? 'moderate';
  String description = group['description'] ?? '',
      tags = _joined(group['tags'] ?? [], ', ');
  String max = '${group['maxMembers'] ?? 10}',
      cc = '${group['minBikeCc'] ?? ''}';
  bool approval = group['requiresApproval'] ?? true;
  final itinerary = _readStops(description);
  if (itinerary.isNotEmpty) {
    description = description.split('\n\n').skip(1).join('\n\n');
  }
  final id = group['id'];
  XFile? photo;
  String? cover;
  _Json? planned;
  final ok = await _editor(
    context,
    'Cài đặt nhóm',
    (update) => [
      _choice('Hiển thị', visibility, {
        'private': 'Riêng tư',
        'public': 'Công khai',
      }, (v) => update(() => visibility = v)),
      if (visibility == 'public')
        const Text(
          'Thông tin đoàn, điểm đi, điểm đến và lộ trình liên kết sẽ hiển thị trong cộng đồng.',
        ),
      SwitchListTile(
        contentPadding: EdgeInsets.zero,
        title: const Text('Cần duyệt khi tham gia'),
        value: approval,
        onChanged: (v) => update(() => approval = v),
      ),
      _field('Mô tả', description, (v) => description = v, lines: 3),
      _choice('Tốc độ', pace, _pace, (v) => pace = v),
      _field('Số thành viên tối đa (2–20)', max, (v) => max = v, number: true),
      _field('Dung tích tối thiểu (cc)', cc, (v) => cc = v, number: true),
      _field('Thẻ, cách nhau bằng dấu phẩy', tags, (v) => tags = v),
      _CoverPicker(
        photo,
        cover == null && group['coverMediaPath'] != null,
        (file) => update(() {
          photo = file;
          cover = '';
        }),
      ),
      OutlinedButton(
        onPressed: () async {
          final selected = await Navigator.of(context).push<_Json>(
            MaterialPageRoute(
              builder: (ctx) => Scaffold(
                appBar: AppBar(title: const Text('Liên kết chuyến nháp')),
                body: _PagedList(
                  api,
                  '/trips/paged',
                  (t, _) => ListTile(
                    title: Text(t['title']),
                    subtitle: Text('${t['originName']} → ${t['destName']}'),
                    onTap: () => Navigator.pop(ctx, t),
                  ),
                  params: const {'status': 'draft'},
                ),
              ),
            ),
          );
          if (selected != null) update(() => planned = selected);
        },
        child: Text(
          planned?['title'] ??
              (group['plannedTripId'] == null
                  ? 'Liên kết chuyến nháp'
                  : 'Đổi chuyến liên kết'),
        ),
      ),
    ],
    () async {
      if (int.tryParse(max) == null || cc != '' && int.tryParse(cc) == null) {
        throw 'Vui lòng nhập số nguyên';
      }
      if (photo != null) {
        cover = await api.uploadFile('/groups/$id/cover/upload-url', photo!);
        photo = null;
      }
      await api._request(
        'PATCH',
        '/groups/$id/settings',
        body: {
          'visibility': visibility,
          'description': _joined([
            groupItinerary(itinerary),
            description,
          ], '\n\n'),
          'pace': pace,
          'tags': _tags(tags),
          'requiresApproval': approval,
          'maxMembers': int.parse(max),
          if (cc != '') 'minBikeCc': int.parse(cc),
          'coverMediaPath': ?cover,
          if (planned != null) 'plannedTripId': planned!['id'],
        },
      );
    },
  );
  if (ok && context.mounted) refresh();
}
