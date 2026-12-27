part of '../../main.dart';

/// RM/24 – group tab: join with a 6-character code, create a room and the
/// list of rooms the rider belongs to.
class GroupsPage extends StatefulWidget {
  const GroupsPage({
    required this.api,
    this.runtime,
    this.refresh,
    this.showTitle = true,
    super.key,
  });
  final RoadMateApi api;
  final bool showTitle;
  final TripRuntime? runtime;
  final ValueListenable<int>? refresh;

  @override
  State<GroupsPage> createState() => _GroupsPageState();
}

class _GroupsPageState extends State<GroupsPage>
    with RefreshableTab<GroupsPage> {
  @override
  ValueListenable<int>? get refreshSignal => widget.refresh;

  final code = TextEditingController();
  late Future<_GroupsData> data = _load();
  bool joining = false;
  String? joinError;
  String? myUserId;
  Timer? _clock;

  @override
  void initState() {
    super.initState();
    // Keeps the departure countdowns ticking.
    _clock = Timer.periodic(const Duration(seconds: 1), (_) {
      if (mounted) setState(() {});
    });
  }

  @override
  void dispose() {
    _clock?.cancel();
    code.dispose();
    super.dispose();
  }

  Future<_GroupsData> _load() async {
    try {
      myUserId ??= (await widget.api.getMe())['id'] as String?;
    } on Object {
      // Only used to highlight "you"; the list still loads.
    }
    final list = await widget.api.getGroups();
    final active = list.where((item) => item['status'] != 'closed').toList();
    final closed = list.where((item) => item['status'] == 'closed').toList();
    // Active rooms show members, code and meeting point: load their details.
    final details = await Future.wait(
      active.map((item) async {
        try {
          return await widget.api.getGroup(item['id'] as String);
        } on Object {
          return item;
        }
      }),
    );
    return _GroupsData(active: details, closed: closed);
  }

  @override
  void reload() => setState(() {
    data = _load();
  });

  Future<void> _openRoom(String groupId) async {
    await Navigator.push(
      context,
      MaterialPageRoute(
        builder: (_) => GroupRoomPage(
          api: widget.api,
          groupId: groupId,
          runtime: widget.runtime,
          myUserId: myUserId,
        ),
      ),
    );
    if (mounted) reload();
  }

  Future<void> _join() async {
    if (joining) return;
    final value = code.text.trim().toUpperCase();
    if (value.length != 6) {
      setState(() => joinError = 'Mã phòng gồm 6 ký tự.');
      return;
    }
    setState(() {
      joining = true;
      joinError = null;
    });
    try {
      final group = await widget.api.joinGroup(value);
      if (!mounted) return;
      code.clear();
      FocusScope.of(context).unfocus();
      await _openRoom(group['id'] as String);
    } on Object catch (exception) {
      if (mounted) setState(() => joinError = '$exception');
    } finally {
      if (mounted) setState(() => joining = false);
    }
  }

  Future<void> _create() async {
    final created = await showModalBottomSheet<Map<String, dynamic>>(
      context: context,
      isScrollControlled: true,
      builder: (_) => SafeArea(
        child: SingleChildScrollView(child: _CreateGroupSheet(api: widget.api)),
      ),
    );
    if (created == null || !mounted) return;
    await _openRoom(created['id'] as String);
  }

  @override
  Widget build(BuildContext context) => RefreshIndicator(
    onRefresh: () async {
      reload();
      try {
        await data;
      } on Object {
        /* FutureBuilder shows the error. */
      }
    },
    child: FutureBuilder<_GroupsData>(
      future: data,
      builder: (context, snapshot) {
        final value = snapshot.data;
        final now = DateTime.now();
        return ListView(
          physics: const AlwaysScrollableScrollPhysics(),
          padding: const EdgeInsets.all(20),
          children: [
            Row(
              children: [
                Expanded(
                  child: Text(
                    widget.showTitle ? 'Đi nhóm' : 'Tham gia đoàn',
                    style: const TextStyle(
                      fontSize: 26,
                      fontWeight: FontWeight.w800,
                    ),
                  ),
                ),
                FilledButton.icon(
                  label: const Text('Tạo nhóm'),
                  onPressed: _create,
                  icon: const Icon(Icons.add),
                ),
              ],
            ),
            const SizedBox(height: 14),
            _JourneyBanner(
              scene: _Scene.dusk,
              onTap: () async {
                await _open(
                  context,
                  CommunityPage(
                    api: widget.api,
                    runtime: widget.runtime,
                    groups: true,
                  ),
                );
                if (mounted) reload();
              },
              child: const Row(
                children: [
                  Flexible(
                    child: Text(
                      'Tìm đoàn công khai',
                      style: TextStyle(
                        color: Colors.white,
                        fontSize: 16,
                        fontWeight: FontWeight.w700,
                      ),
                    ),
                  ),
                  SizedBox(width: 6),
                  Icon(
                    Icons.arrow_forward_rounded,
                    size: 19,
                    color: Colors.white,
                  ),
                ],
              ),
            ),
            const SizedBox(height: 8),
            Card(
              child: Padding(
                padding: const EdgeInsets.all(16),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    const Text(
                      'Tham gia bằng mã 6 ký tự',
                      style: TextStyle(fontWeight: FontWeight.w800),
                    ),
                    const SizedBox(height: 10),
                    TextField(
                      controller: code,
                      maxLength: 6,
                      textAlign: TextAlign.center,
                      textCapitalization: TextCapitalization.characters,
                      textInputAction: TextInputAction.go,
                      onSubmitted: (_) => _join(),
                      inputFormatters: [
                        FilteringTextInputFormatter.allow(
                          RegExp('[a-zA-Z0-9]'),
                        ),
                      ],
                      style: const TextStyle(
                        fontSize: 26,
                        fontWeight: FontWeight.w800,
                        letterSpacing: 10,
                      ),
                      decoration: InputDecoration(
                        hintText: '••••••',
                        hintStyle: TextStyle(
                          letterSpacing: 10,
                          fontSize: 22,
                          color: Theme.of(context).colorScheme.onSurfaceVariant,
                        ),
                        counterText: '',
                        errorText: joinError,
                        errorMaxLines: 3,
                      ),
                    ),
                    const SizedBox(height: 10),
                    FilledButton(
                      onPressed: joining ? null : _join,
                      child: Text(joining ? 'Đang vào phòng…' : 'Tham gia'),
                    ),
                  ],
                ),
              ),
            ),
            if (snapshot.connectionState == ConnectionState.waiting &&
                value == null)
              const Padding(
                padding: EdgeInsets.all(24),
                child: Center(child: CircularProgressIndicator()),
              )
            else if (snapshot.hasError)
              ErrorBanner(snapshot.error.toString())
            else if (value != null) ...[
              const SectionLabel('Phòng đang hoạt động'),
              if (value.active.isEmpty)
                const EmptyState(
                  text:
                      'Chưa có phòng nào. Tạo phòng mới hoặc nhập mã '
                      'bạn bè gửi để đi chung đoàn.',
                ),
              for (final group in value.active)
                _GroupCard(
                  group: group,
                  now: now,
                  myUserId: myUserId,
                  onOpen: () => _openRoom(group['id'] as String),
                ),
              if (value.closed.isNotEmpty) ...[
                const SectionLabel('Đã kết thúc'),
                for (final group in value.closed)
                  Card(
                    child: ListTile(
                      leading: const Icon(Icons.groups_outlined),
                      title: Text(group['name'] as String? ?? 'Nhóm'),
                      subtitle: Text('${group['memberCount']} thành viên'),
                      trailing: const Icon(Icons.chevron_right),
                      onTap: () => _openRoom(group['id'] as String),
                    ),
                  ),
              ],
            ],
          ],
        );
      },
    ),
  );
}

class _GroupsData {
  const _GroupsData({required this.active, required this.closed});
  final List<Map<String, dynamic>> active;
  final List<Map<String, dynamic>> closed;
}

class _GroupCard extends StatelessWidget {
  const _GroupCard({
    required this.group,
    required this.now,
    required this.myUserId,
    required this.onOpen,
  });
  final Map<String, dynamic> group;
  final DateTime now;
  final String? myUserId;
  final VoidCallback onOpen;

  @override
  Widget build(BuildContext context) {
    final members = groupMembers(group);
    final leader = GroupRules.leaderOf(members);
    final meeting = group['meeting'] as Map?;
    final countdown = departCountdown(parseTime(group['departAt']), now);
    final count = members.isEmpty
        ? (group['memberCount'] as num?)?.toInt() ?? 0
        : members.length;
    final stragglers = GroupRules.distantRiders(
      members,
      now,
      group['status'],
    ).length;
    return Card(
      child: InkWell(
        borderRadius: BorderRadius.circular(18),
        onTap: onOpen,
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Expanded(
                    child: Text(
                      group['name'] as String? ?? 'Nhóm',
                      style: const TextStyle(
                        fontSize: 17,
                        fontWeight: FontWeight.w800,
                      ),
                    ),
                  ),
                  if (group['code'] != null)
                    Chip(
                      visualDensity: VisualDensity.compact,
                      backgroundColor: Theme.of(context)
                          .colorScheme
                          .primaryContainer,
                      side: BorderSide.none,
                      label: Text(
                        group['code'] as String,
                        style: TextStyle(
                          fontWeight: FontWeight.w700,
                          letterSpacing: .6,
                          color: Theme.of(context).colorScheme.primary,
                        ),
                      ),
                    ),
                ],
              ),
              if (members.isNotEmpty)
                Padding(
                  padding: const EdgeInsets.only(top: 4, bottom: 6),
                  child: SizedBox(
                    height: 34,
                    child: Stack(
                      children: [
                        for (var i = 0; i < members.length && i < 7; i++)
                          Positioned(
                            left: i * 24.0,
                            child: CircleAvatar(
                              radius: 17,
                              backgroundColor: Theme.of(context)
                                  .colorScheme
                                  .surface,
                              child: InitialAvatar(
                                members[i]['name'] as String?,
                                radius: 15,
                              ),
                            ),
                          ),
                      ],
                    ),
                  ),
                ),
              Text(
                '$count thành viên · ${groupStatusLabel(group['status'] as String?)}'
                '${leader == null ? '' : ' · trưởng đoàn: ${leader['userId'] == myUserId ? 'bạn' : leader['name']}'}',
                style: TextStyle(
                  color: Theme.of(context).colorScheme.onSurfaceVariant,
                ),
              ),
              if (stragglers > 0)
                Padding(
                  padding: const EdgeInsets.only(top: 4),
                  child: Row(
                    children: [
                      Icon(
                        Icons.warning_amber_rounded,
                        size: 18,
                        color: RoadMateColors.warningText(context),
                      ),
                      const SizedBox(width: 6),
                      Expanded(
                        child: Text(
                          '$stragglers người cách trưởng đoàn hơn 2 km',
                          style: TextStyle(
                            color: RoadMateColors.warningText(context),
                            fontWeight: FontWeight.w700,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              if (group['destName'] != null)
                ListTile(
                  contentPadding: EdgeInsets.zero,
                  leading: const Icon(Icons.route),
                  title: Text(
                    "${meeting?['name'] ?? group['originName'] ?? 'Điểm hẹn'} → ${group['destName']}",
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                  ),
                )
              else if (meeting != null)
                ListTile(
                  contentPadding: EdgeInsets.zero,
                  leading: const Icon(Icons.flag_outlined),
                  title: const Text('Điểm tập trung'),
                  subtitle: Text(
                    meeting['name'] as String? ?? 'Đã chọn trên bản đồ',
                  ),
                ),
              Row(
                children: [
                  if (countdown != null && group['status'] == 'open')
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            'Xuất phát sau',
                            style: TextStyle(
                              color: Theme.of(context)
                                  .colorScheme
                                  .onSurfaceVariant,
                            ),
                          ),
                          Text(
                            countdown,
                            style: const TextStyle(
                              fontSize: 20,
                              fontWeight: FontWeight.w800,
                              fontFeatures: [FontFeature.tabularFigures()],
                            ),
                          ),
                        ],
                      ),
                    )
                  else
                    const Spacer(),
                  FilledButton(
                    onPressed: onOpen,
                    child: const Text('Vào phòng'),
                  ),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _CreateGroupSheet extends StatefulWidget {
  const _CreateGroupSheet({required this.api});
  final RoadMateApi api;

  @override
  State<_CreateGroupSheet> createState() => _CreateGroupSheetState();
}

class _CreateGroupSheetState extends State<_CreateGroupSheet> {
  final name = TextEditingController();
  Map<String, dynamic>? meeting, destination, created;
  final stops = <Map<String, dynamic>>[];
  DateTime? departAt;
  bool saving = false;
  String? error;

  @override
  void dispose() {
    name.dispose();
    super.dispose();
  }

  Future<void> _pickStop({bool last = false}) async {
    FocusScope.of(context).unfocus();
    final place = await PlaceSearchPage.pick(
      context,
      widget.api,
      last ? 'Điểm đến' : 'Điểm dừng',
    );
    if (place == null ||
        place['lat'] == null ||
        place['lng'] == null ||
        !mounted) {
      return;
    }
    setState(() {
      if (last) {
        destination = place;
      } else {
        stops.add(place);
      }
    });
  }

  Future<void> _pickMeeting() async {
    FocusScope.of(context).unfocus();
    final place = await PlaceSearchPage.pick(
      context,
      widget.api,
      'Điểm tập trung',
    );
    if (place != null && place['lat'] != null && mounted) {
      setState(() => meeting = place);
    }
  }

  Future<void> _save() async {
    final value = name.text.trim();
    if (value.isEmpty) {
      setState(() => error = 'Đặt tên cho phòng.');
      return;
    }
    if (destination != null && meeting == null) {
      setState(() => error = 'Chọn điểm tập trung cho lộ trình.');
      return;
    }
    setState(() {
      saving = true;
      error = null;
    });
    try {
      created ??= await widget.api.createGroup(
        name: value,
        meetingName: meeting?['name'] as String?,
        meetingLat: asDouble(meeting?['lat']),
        meetingLng: asDouble(meeting?['lng']),
        departAt: departAt,
      );
      if (destination != null) {
        await widget.api.setGroupRoute(
          created!['id'] as String,
          destination!,
          origin: meeting,
          description: groupItinerary(stops),
        );
      }
      if (mounted) Navigator.pop(context, created);
    } on Object catch (exception) {
      if (mounted) {
        setState(
          () => error = created == null
              ? '$exception'
              : 'Đã tạo phòng nhưng chưa lưu được lộ trình. Hãy thử lại. $exception',
        );
      }
    } finally {
      if (mounted) setState(() => saving = false);
    }
  }

  @override
  Widget build(BuildContext context) => Padding(
    padding: EdgeInsets.fromLTRB(
      20,
      20,
      20,
      MediaQuery.viewInsetsOf(context).bottom + 20,
    ),
    child: Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const Text(
          'Tạo phòng đi nhóm',
          style: TextStyle(fontSize: 20, fontWeight: FontWeight.w800),
        ),
        Text(
          'Bạn là trưởng đoàn. Gửi mã phòng cho bạn bè để cùng tham gia.',
          style: TextStyle(
            color: Theme.of(context).colorScheme.onSurfaceVariant,
          ),
        ),
        const SizedBox(height: 12),
        TextField(
          controller: name,
          enabled: !saving && created == null,
          textCapitalization: TextCapitalization.sentences,
          decoration: const InputDecoration(
            labelText: 'Tên phòng',
            hintText: 'Hội phượt SG – Đà Lạt',
          ),
        ),
        const SizedBox(height: 8),
        ListTile(
          contentPadding: EdgeInsets.zero,
          leading: const Icon(Icons.flag_outlined),
          title: const Text('Điểm tập trung'),
          subtitle: Text(meeting?['name'] as String? ?? 'Không bắt buộc'),
          trailing: const Icon(Icons.chevron_right),
          onTap: saving || created != null ? null : _pickMeeting,
        ),
        for (var i = 0; i < stops.length; i++)
          ListTile(
            contentPadding: EdgeInsets.zero,
            leading: const Icon(Icons.more_vert),
            title: Text('${i + 1}. ${stops[i]['name']}'),
            trailing: IconButton(
              tooltip: 'Bỏ điểm dừng',
              icon: const Icon(Icons.close),
              onPressed: saving
                  ? null
                  : () => setState(() => stops.removeAt(i)),
            ),
          ),
        ListTile(
          contentPadding: EdgeInsets.zero,
          leading: const Icon(Icons.location_on_outlined),
          title: const Text('Điểm đến'),
          subtitle: Text(
            destination?['name'] as String? ?? 'Chọn để cùng đi một tuyến',
          ),
          trailing: const Icon(Icons.chevron_right),
          onTap: saving ? null : () => _pickStop(last: true),
        ),
        if (meeting != null && destination != null) ...[
          if (stops.length < 8)
            TextButton.icon(
              onPressed: saving ? null : _pickStop,
              icon: const Icon(Icons.add),
              label: const Text('Thêm điểm dừng'),
            ),
          if (stops.isNotEmpty)
            const Text('Tên và toạ độ điểm dừng sẽ được ghi trong mô tả nhóm.'),
          _GroupRoutePreview(
            widget.api,
            GroupRoutePlan(meeting!, List.of(stops), destination!),
          ),
        ],
        ListTile(
          contentPadding: EdgeInsets.zero,
          leading: const Icon(Icons.schedule),
          title: const Text('Giờ xuất phát'),
          subtitle: Text(
            departAt == null
                ? 'Không bắt buộc'
                : '${formatClock(departAt!)} ${formatDate(departAt!)}',
          ),
          trailing: const Icon(Icons.chevron_right),
          onTap: saving || created != null
              ? null
              : () async {
                  final picked = await pickDepartTime(context, departAt);
                  if (mounted) setState(() => departAt = picked);
                },
        ),
        if (error != null) ErrorBanner(error!),
        const SizedBox(height: 8),
        FilledButton(
          onPressed: saving ? null : _save,
          child: Text(
            saving
                ? 'Đang lưu…'
                : created != null
                ? 'Thử lưu lại lộ trình'
                : 'Tạo phòng',
          ),
        ),
        if (created != null && !saving)
          TextButton(
            onPressed: () => Navigator.pop(context, created),
            child: const Text('Vào phòng để chỉnh sau'),
          ),
      ],
    ),
  );
}
