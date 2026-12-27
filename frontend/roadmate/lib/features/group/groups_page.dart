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

  late Future<_GroupsData> data = _load();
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
          return {...item, ...await widget.api.getGroup(item['id'] as String)};
        } on Object {
          return item;
        }
      }),
    );
    final prefs = await SharedPreferences.getInstance();
    for (final g in details) {
      final latest = g['lastMessage'];
      final seen = prefs.getString(_seenKey(myUserId, g['id']));
      g['unread'] =
          latest != null &&
          myUserId != null &&
          latest['senderId'] != myUserId &&
          latest['id'] != seen;
    }
    details.sort((a, b) {
      int rank(_Json g) => g['status'] == 'riding'
          ? 0
          : g['unread'] == true
          ? 1
          : 2;
      final status = rank(a).compareTo(rank(b));
      if (status != 0) return status;
      return (b['lastMessage']?['createdAt'] ?? '').toString().compareTo(
        (a['lastMessage']?['createdAt'] ?? '').toString(),
      );
    });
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
    final group = await showModalBottomSheet<_Json>(
      context: context,
      showDragHandle: true,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (_) => _JoinRoom(widget.api),
    );
    if (group != null && mounted) await _openRoom(group['id']);
  }

  Future<void> _chat(_Json group) async {
    await _open(
      context,
      GroupChatPage(
        api: widget.api,
        group: group,
        myUserId: myUserId,
        runtime: widget.runtime,
      ),
    );
    if (mounted) reload();
  }

  Future<void> _create() async {
    await _createRoom(context, widget.api, widget.runtime);
    if (mounted) reload();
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
            const SizedBox(height: 12),
            Wrap(
              spacing: 8,
              runSpacing: 6,
              children: [
                OutlinedButton.icon(
                  onPressed: _join,
                  icon: const Icon(Icons.key_outlined),
                  label: const Text('Nhập mã'),
                ),
                FilledButton.tonalIcon(
                  onPressed: () async {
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
                  icon: const Icon(Icons.travel_explore),
                  label: const Text('Tìm đoàn'),
                ),
              ],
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
                  onChat: () => _chat(group),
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
    required this.onChat,
  });
  final Map<String, dynamic> group;
  final DateTime now;
  final String? myUserId;
  final VoidCallback onOpen, onChat;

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
    final latest = group['lastMessage'];
    final unread = group['unread'] == true;
    final route = _joined([
      meeting?['name'] ?? group['originName'],
      group['destName'],
    ], ' → ');
    final colors = Theme.of(context).colorScheme;
    return Card(
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onOpen,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(14, 14, 10, 6),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  SizedBox(
                    width: 60,
                    height: 58,
                    child: Stack(
                      children: [
                        for (
                          var i = math.min(2, members.length) - 1;
                          i >= 0;
                          i--
                        )
                          Positioned(
                            left: i * 18,
                            top: i * 16,
                            child: CircleAvatar(
                              radius: 21,
                              backgroundColor: colors.surface,
                              child: _avatar(members[i]),
                            ),
                          ),
                        if (members.isEmpty)
                          const _IconTile(Icons.groups_outlined),
                      ],
                    ),
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          group['name'] ?? 'Nhóm',
                          style: Theme.of(context).textTheme.titleMedium,
                        ),
                        Text(
                          '$count thành viên · ${groupStatusLabel(group['status'])}',
                          style: Theme.of(context).textTheme.bodySmall,
                        ),
                        if (leader != null)
                          Text(
                            "Trưởng đoàn · ${leader['userId'] == myUserId ? 'Bạn' : leader['name']}",
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: Theme.of(context).textTheme.bodySmall,
                          ),
                      ],
                    ),
                  ),
                  IconButton.filledTonal(
                    tooltip: 'Mở trò chuyện',
                    onPressed: onChat,
                    icon: Badge(
                      isLabelVisible: unread,
                      child: const Icon(Icons.chat_bubble_outline),
                    ),
                  ),
                ],
              ),
              if (latest != null)
                InkWell(
                  onTap: onChat,
                  child: Padding(
                    padding: const EdgeInsets.only(top: 12, bottom: 6),
                    child: Row(
                      children: [
                        Expanded(
                          child: Text(
                            "${latest['senderId'] == myUserId ? 'Bạn' : latest['senderName']}: ${latest['text']}",
                            maxLines: 2,
                            overflow: TextOverflow.ellipsis,
                            style: TextStyle(
                              fontWeight: unread
                                  ? FontWeight.w800
                                  : FontWeight.w400,
                            ),
                          ),
                        ),
                        const SizedBox(width: 8),
                        Text(
                          _elapsed(latest['createdAt']),
                          style: Theme.of(context).textTheme.bodySmall,
                        ),
                      ],
                    ),
                  ),
                ),
              if (stragglers > 0)
                Text(
                  '$stragglers người cách trưởng đoàn hơn 2 km',
                  style: TextStyle(
                    color: RoadMateColors.warningText(context),
                    fontWeight: FontWeight.bold,
                  ),
                ),
              if (route.isNotEmpty)
                Padding(
                  padding: const EdgeInsets.only(top: 10),
                  child: Row(
                    children: [
                      Icon(
                        Icons.push_pin_outlined,
                        size: 16,
                        color: colors.primary,
                      ),
                      const SizedBox(width: 6),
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
              const Divider(height: 18),
              Row(
                children: [
                  Expanded(
                    child: Text(
                      countdown != null && group['status'] == 'open'
                          ? 'Xuất phát sau $countdown'
                          : _departure(group),
                      style: Theme.of(context).textTheme.bodySmall,
                    ),
                  ),
                  TextButton(onPressed: onOpen, child: const Text('Vào phòng')),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}

String _seenKey(String? user, String group) => 'chat.seen.$user.$group';

class _JoinRoom extends StatefulWidget {
  const _JoinRoom(this.api);
  final RoadMateApi api;
  @override
  State<_JoinRoom> createState() => _JoinRoomState();
}

class _JoinRoomState extends State<_JoinRoom> {
  bool busy = false;
  String code = '';
  String? error;
  Future<void> join() async {
    if (busy) return;
    if (code.length != 6) {
      setState(() => error = 'Mã phòng gồm 6 ký tự.');
      return;
    }
    setState(() {
      busy = true;
      error = null;
    });
    try {
      final group = await widget.api.joinGroup(code.toUpperCase());
      if (mounted) Navigator.pop(context, group);
    } catch (e) {
      if (mounted) {
        setState(() {
          busy = false;
          error = '$e';
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) => SafeArea(
    child: SingleChildScrollView(
      padding: EdgeInsets.fromLTRB(
        20,
        0,
        20,
        20 + MediaQuery.viewInsetsOf(context).bottom,
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(
            'Tham gia bằng mã 6 ký tự',
            style: Theme.of(context).textTheme.titleLarge,
          ),
          const SizedBox(height: 16),
          TextField(
            autofocus: true,
            readOnly: busy,
            maxLength: 6,
            textAlign: TextAlign.center,
            textCapitalization: TextCapitalization.characters,
            textInputAction: TextInputAction.go,
            onChanged: (v) => code = v,
            onSubmitted: (_) => join(),
            inputFormatters: [
              FilteringTextInputFormatter.allow(RegExp('[a-zA-Z0-9]')),
            ],
            style: const TextStyle(
              fontSize: 24,
              fontWeight: FontWeight.bold,
              letterSpacing: 8,
            ),
            decoration: InputDecoration(
              hintText: '••••••',
              counterText: '',
              errorText: error,
              errorMaxLines: 3,
            ),
          ),
          const SizedBox(height: 16),
          FilledButton(
            onPressed: busy ? null : join,
            child: Text(busy ? 'Đang vào phòng…' : 'Tham gia'),
          ),
        ],
      ),
    ),
  );
}

Future<void> _createRoom(
  BuildContext context,
  RoadMateApi api,
  TripRuntime? runtime,
) async {
  final created = await showModalBottomSheet<_Json>(
    context: context,
    isScrollControlled: true,
    useSafeArea: true,
    showDragHandle: true,
    builder: (_) => SafeArea(
      child: SingleChildScrollView(child: _CreateGroupSheet(api: api)),
    ),
  );
  if (created == null || !context.mounted) return;
  await _open(
    context,
    GroupRoomPage(
      api: api,
      groupId: created['id'],
      runtime: runtime,
      myUserId: created['leaderId'],
    ),
  );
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
