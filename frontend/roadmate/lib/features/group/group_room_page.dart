part of '../../main.dart';

/// RM/25 – group room: live member map, straggler warning, member list,
/// meeting point and the leader's controls. The room is polled every few
/// seconds; members' positions come from their trips' heartbeats once each
/// rider attaches the trip to the group.
class GroupRoomPage extends StatefulWidget {
  const GroupRoomPage({
    required this.api,
    required this.groupId,
    this.runtime,
    this.myUserId,
    this.pollInterval = const Duration(seconds: 10),
    super.key,
  });
  final RoadMateApi api;
  final String groupId;
  final TripRuntime? runtime;
  final String? myUserId;
  final Duration pollInterval;

  @override
  State<GroupRoomPage> createState() => _GroupRoomPageState();
}

class _GroupRoomPageState extends State<GroupRoomPage> {
  Map<String, dynamic>? group;
  String? myUserId;
  GroupRoutePlan? plan;
  TripDraft? draft;
  List<LatLng> routeLine = const [];
  bool routeFailed = false;
  String? error;
  bool busy = false;
  int _request = 0;
  Timer? _poll;
  Timer? _clock;

  Future<void> _calculate(GroupRoutePlan route) async {
    try {
      final result = await route.calculate(widget.api);
      if (mounted && plan == route) {
        setState(() {
          draft = result;
          routeLine = decodePolyline(result.route['polyline'] as String?);
        });
      }
    } on Object {
      if (mounted && plan == route) setState(() => routeFailed = true);
    }
  }

  void _updatePlan(GroupRoutePlan? next) {
    if (plan?.signature == next?.signature) return;
    plan = next;
    draft = null;
    routeLine = const [];
    routeFailed = false;
    if (next != null) unawaited(_calculate(next));
  }

  Future<void> _setDestination() async {
    final dest = await PlaceSearchPage.pick(context, widget.api, 'Điểm đến');
    if (!mounted ||
        dest == null ||
        dest['lat'] == null ||
        dest['lng'] == null) {
      return;
    }
    await _run(
      () => widget.api.setGroupRoute(
        widget.groupId,
        dest,
        origin: group?['meeting'] as Map<String, dynamic>?,
      ),
      done: 'Đã cập nhật điểm đến',
    );
  }

  void _joinRide() {
    final runtime = widget.runtime;
    final selected = draft;
    if (runtime == null ||
        runtime.activeTripId != null ||
        selected == null ||
        group?['status'] != 'riding') {
      return;
    }
    Navigator.push(
      context,
      MaterialPageRoute(
        builder: (_) => TripSafetyPage(
          api: widget.api,
          runtime: runtime,
          draft: selected,
          groupId: widget.groupId,
          groupName: group?['name'] as String?,
        ),
      ),
    );
  }

  @override
  void initState() {
    super.initState();
    myUserId = widget.myUserId;
    unawaited(_load());
    _poll = Timer.periodic(widget.pollInterval, (_) => unawaited(_load()));
    // Refreshes the departure countdown and "x phút trước" labels.
    _clock = Timer.periodic(const Duration(seconds: 1), (_) {
      if (mounted) setState(() {});
    });
  }

  @override
  void dispose() {
    _poll?.cancel();
    _clock?.cancel();
    super.dispose();
  }

  Future<void> _load() async {
    final request = ++_request;
    try {
      myUserId ??= (await widget.api.getMe())['id'] as String?;
      final value = await widget.api.getGroup(widget.groupId);
      if (mounted && request == _request) {
        setState(() {
          group = value;
          _updatePlan(GroupRoutePlan.fromGroup(value));
          if (value['status'] == 'closed' &&
              widget.runtime?.tripGroupId == widget.groupId) {
            widget.runtime?.receiveGroup(value);
          }
          error = null;
        });
      }
    } on Object catch (exception) {
      if (mounted && request == _request) {
        setState(() {
          final revoked =
              exception is RoadMateApiException &&
              [403, 404].contains(exception.statusCode);
          if (revoked) {
            group = null;
            _updatePlan(null);
            _poll?.cancel();
            if (widget.runtime?.tripGroupId == widget.groupId) {
              widget.runtime?.setTripGroup(null);
            }
          }
          error = revoked
              ? 'Bạn không còn quyền truy cập nhóm này.'
              : 'Mất kết nối · Vị trí có thể đã cũ';
        });
      }
    }
  }

  bool get isLeader => group != null && group!['leaderId'] == myUserId;

  Future<void> _run(Future<void> Function() action, {String? done}) async {
    setState(() => busy = true);
    final messenger = ScaffoldMessenger.of(context);
    try {
      await action();
      if (done != null) {
        messenger.showSnackBar(SnackBar(content: Text(done)));
      }
      await _load();
    } on Object catch (exception) {
      messenger.showSnackBar(SnackBar(content: Text('$exception')));
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<bool> _confirm(String title, String body) async =>
      await showDialog<bool>(
        context: context,
        builder: (context) => AlertDialog(
          title: Text(title),
          content: Text(body),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(context, false),
              child: const Text('Huỷ'),
            ),
            FilledButton(
              onPressed: () => Navigator.pop(context, true),
              child: const Text('Đồng ý'),
            ),
          ],
        ),
      ) ==
      true;

  Future<void> _setMeetingPoint() async {
    final place = await PlaceSearchPage.pick(
      context,
      widget.api,
      'Điểm tập trung',
    );
    if (place == null || place['lat'] == null || !mounted) return;
    final departAt = await pickDepartTime(
      context,
      parseTime(group?['departAt'])?.toLocal(),
    );
    if (!mounted) return;
    await _run(
      () => widget.api.setMeetingPoint(
        widget.groupId,
        name: place['name'] as String?,
        lat: asDouble(place['lat'])!,
        lng: asDouble(place['lng'])!,
        departAt: departAt,
      ),
      done: 'Đã cập nhật điểm tập trung',
    );
  }

  Future<void> _start() async {
    if (!await _confirm(
      'Cả đoàn xuất phát?',
      'RoadMate sẽ bật cảnh báo tụt đoàn. Mỗi thành viên tự bắt đầu chuyến và chọn chia sẻ vị trí.',
    )) {
      return;
    }
    await _run(
      () => widget.api.startGroup(widget.groupId),
      done: 'Đã xuất phát',
    );
  }

  Future<void> _close() async {
    if (!await _confirm(
      'Kết thúc nhóm?',
      'Mọi người sẽ không gửi tin nhắn hay chia sẻ vị trí trong nhóm này nữa.',
    )) {
      return;
    }
    await _run(
      () => widget.api.closeGroup(widget.groupId),
      done: 'Đã kết thúc nhóm',
    );
  }

  Future<void> _leave() async {
    if (!await _confirm('Rời nhóm?', 'Bạn có thể vào lại bằng mã mời.')) return;
    if (!mounted) return;
    final navigator = Navigator.of(context);
    final messenger = ScaffoldMessenger.of(context);
    setState(() => busy = true);
    try {
      // Stop sharing the trip's position with a group we no longer belong to.
      final runtime = widget.runtime;
      final tripId = runtime?.activeTripId;
      if (tripId != null && runtime?.tripGroupId == widget.groupId) {
        await widget.api.attachTripToGroup(tripId, null);
        runtime!.setTripGroup(null);
      }
      await widget.api.leaveGroup(widget.groupId);
      _poll?.cancel();
      navigator.pop(true);
    } on Object catch (exception) {
      messenger.showSnackBar(SnackBar(content: Text('$exception')));
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> _regenerateCode() async {
    if (!await _confirm(
      'Đổi mã mời?',
      'Mã cũ sẽ không dùng được nữa. Thành viên hiện tại vẫn ở trong nhóm.',
    )) {
      return;
    }
    await _run(
      () => widget.api.regenerateGroupCode(widget.groupId),
      done: 'Đã tạo mã mời mới',
    );
  }

  Future<void> _remove(Map<String, dynamic> member) async {
    if (!await _confirm(
      'Xoá ${member['name']} khỏi nhóm?',
      'Người này sẽ không còn thấy vị trí và tin nhắn của nhóm.',
    )) {
      return;
    }
    await _run(
      () => widget.api.removeGroupMember(
        widget.groupId,
        member['userId'] as String,
      ),
      done: 'Đã xoá thành viên',
    );
  }

  Future<void> _toggleShareLocation(bool attached) async {
    final runtime = widget.runtime;
    final tripId = runtime?.activeTripId;
    if (runtime == null || tripId == null) return;
    await _run(
      () async {
        await widget.api.attachTripToGroup(
          tripId,
          attached ? null : widget.groupId,
        );
        if (runtime.activeTripId == tripId) {
          runtime.setTripGroup(attached ? null : widget.groupId);
        }
      },
      done: attached
          ? 'Đã dừng cập nhật. Vị trí cuối có thể còn hiển thị tối đa 5 phút.'
          : 'Đã bật chia sẻ cho các lần cập nhật tiếp theo',
    );
  }

  void _openChat() {
    final value = group;
    if (value == null) return;
    unawaited(
      Navigator.push(
        context,
        MaterialPageRoute(
          builder: (_) => GroupChatPage(
            api: widget.api,
            group: value,
            myUserId: myUserId,
            runtime: widget.runtime,
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final value = group;
    if (value == null) {
      return Scaffold(
        appBar: AppBar(title: const Text('Nhóm')),
        body: error == null
            ? const Center(child: CircularProgressIndicator())
            : ListView(
                padding: const EdgeInsets.all(20),
                children: [
                  ErrorBanner(error!),
                  FilledButton(onPressed: _load, child: const Text('Thử lại')),
                ],
              ),
      );
    }
    final now = DateTime.now();
    final members = groupMembers(value);
    final stragglers = GroupRules.distantRiders(members, now, value['status']);
    final wide = MediaQuery.sizeOf(context).width >= 650;
    final meeting = value['meeting'] as Map? ?? _groupPlace(value, 'origin');
    final destination = _groupPlace(value, 'dest');
    final departAt = parseTime(value['departAt']);
    final countdown = value['status'] == 'open'
        ? departCountdown(departAt, now)
        : null;
    final status = value['status'] as String?;
    final closed = status == 'closed';
    final runtime = widget.runtime;
    return Scaffold(
      appBar: AppBar(
        title: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              value['name'] as String? ?? 'Nhóm',
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
            ),
            Text(
              '${members.length} thành viên · ${groupStatusLabel(status)}',
              style: const TextStyle(fontSize: 13, color: Colors.white70),
            ),
          ],
        ),
        actions: [
          IconButton(
            tooltip: 'Chat nhóm',
            onPressed: closed ? null : _openChat,
            icon: const Icon(Icons.chat_bubble_outline),
          ),
          if (!closed || !isLeader)
            PopupMenuButton<String>(
              onSelected: (action) => switch (action) {
                'settings' => _groupSettings(context, widget.api, value, _load),
                'requests' => _open(
                  context,
                  _Requests(widget.api, groupId: widget.groupId),
                ),
                'inventory' => _open(
                  context,
                  InventoryPage(api: widget.api, groupId: widget.groupId),
                ),
                'meeting' => _setMeetingPoint(),
                'code' => _regenerateCode(),
                'close' => _close(),
                _ => _leave(),
              },
              itemBuilder: (context) => [
                const PopupMenuItem(
                  value: 'inventory',
                  child: Text('Đồ chung của nhóm'),
                ),
                if (isLeader && !closed) ...[
                  const PopupMenuItem(
                    value: 'settings',
                    child: Text('Cài đặt nhóm'),
                  ),
                  const PopupMenuItem(
                    value: 'requests',
                    child: Text('Yêu cầu tham gia'),
                  ),
                  const PopupMenuItem(
                    value: 'meeting',
                    child: Text('Đặt điểm tập trung'),
                  ),
                  const PopupMenuItem(value: 'code', child: Text('Đổi mã mời')),
                  const PopupMenuItem(
                    value: 'close',
                    child: Text('Kết thúc nhóm'),
                  ),
                ],
                if (!isLeader)
                  const PopupMenuItem(value: 'leave', child: Text('Rời nhóm')),
              ],
            ),
        ],
      ),
      body: Column(
        children: [
          if (busy) const LinearProgressIndicator(),
          if (error != null)
            Material(
              color: RoadMateColors.amber,
              child: ListTile(
                dense: true,
                title: Text(
                  error!,
                  style: const TextStyle(color: RoadMateColors.ink),
                ),
                trailing: IconButton(
                  tooltip: 'Thử lại',
                  icon: const Icon(Icons.refresh, color: RoadMateColors.ink),
                  onPressed: _load,
                ),
              ),
            ),
          if (stragglers.isNotEmpty && error == null)
            _StragglerBanner(
              member: stragglers.first,
              now: now,
              count: stragglers.length,
            ),
          Expanded(
            child: Flex(
              direction: wide ? Axis.horizontal : Axis.vertical,
              children: [
                Expanded(
                  flex: 5,
                  child: _GroupMap(
                    distant: stragglers,
                    members: closed ? const [] : members,
                    route: routeLine,
                    destination: destination == null
                        ? null
                        : _coordinate(destination),
                    stops: plan?.stops.map(_coordinate).toList() ?? const [],
                    meeting: meeting == null
                        ? null
                        : LatLng(
                            asDouble(meeting['lat'])!,
                            asDouble(meeting['lng'])!,
                          ),
                    me: closed ? null : runtime?.latestPoint,
                    myUserId: myUserId,
                    now: now,
                  ),
                ),
                Expanded(
                  flex: 6,
                  child: ListView(
                    padding: const EdgeInsets.fromLTRB(16, 12, 16, 16),
                    children: [
                      if (!closed)
                        Row(
                          children: [
                            Expanded(
                              child: Chip(
                                avatar: const Icon(Icons.key, size: 16),
                                label: Text('Mã ${value['code'] ?? '------'}'),
                              ),
                            ),
                            TextButton.icon(
                              onPressed: () => SharePlus.instance.share(
                                ShareParams(text: groupInviteText(value)),
                              ),
                              icon: const Icon(Icons.share),
                              label: const Text('Mời bạn bè'),
                            ),
                          ],
                        ),
                      Card(
                        child: ListTile(
                          leading: const Icon(Icons.flag_outlined),
                          title: Text(
                            meeting == null
                                ? 'Chưa có điểm tập trung'
                                : 'Điểm hẹn: ${meeting['name'] ?? 'đã chọn trên bản đồ'}',
                          ),
                          subtitle: Text(
                            countdown != null
                                ? 'Xuất phát sau $countdown'
                                : departAt != null
                                ? 'Giờ hẹn ${formatClock(departAt)} ${formatDate(departAt)}'
                                : 'Chưa hẹn giờ xuất phát',
                          ),
                          trailing: isLeader && !closed
                              ? IconButton(
                                  tooltip: 'Đặt điểm tập trung',
                                  onPressed: busy ? null : _setMeetingPoint,
                                  icon: const Icon(
                                    Icons.edit_location_alt_outlined,
                                  ),
                                )
                              : null,
                        ),
                      ),
                      Card(
                        child: ListTile(
                          leading: const Icon(Icons.location_on_outlined),
                          title: Text(
                            destination == null
                                ? 'Chưa có điểm đến'
                                : "Điểm đến: ${destination['name'] ?? 'Đã chọn trên bản đồ'}",
                          ),
                          subtitle: plan == null
                              ? null
                              : Text(
                                  [
                                    if (plan!.stops.isNotEmpty)
                                      plan!.stops
                                          .map((s) => s['name'])
                                          .join(' → '),
                                    if (draft != null)
                                      _routeSummary(draft!.route)
                                    else if (routeFailed)
                                      'Không tải được lộ trình'
                                    else
                                      'Đang tìm đường…',
                                  ].join('\n'),
                                ),
                          trailing: isLeader && !closed
                              ? IconButton(
                                  tooltip: 'Đặt điểm đến',
                                  onPressed: busy ? null : _setDestination,
                                  icon: const Icon(
                                    Icons.edit_location_alt_outlined,
                                  ),
                                )
                              : null,
                        ),
                      ),
                      if (routeFailed)
                        TextButton.icon(
                          onPressed: () {
                            setState(() => routeFailed = false);
                            unawaited(_calculate(plan!));
                          },
                          icon: const Icon(Icons.refresh),
                          label: const Text('Thử lại lộ trình'),
                        ),
                      if (status == 'riding' &&
                          plan != null &&
                          runtime != null &&
                          runtime.activeTripId == null)
                        FilledButton.icon(
                          onPressed: draft == null || busy || error != null
                              ? null
                              : _joinRide,
                          icon: const Icon(Icons.navigation),
                          label: const Text('Bắt đầu chuyến đi cùng đoàn'),
                        )
                      else if (!closed &&
                          (runtime?.isTracking == true || plan == null))
                        _shareLocationCard(runtime),
                      if (isLeader && status == 'open')
                        Padding(
                          padding: const EdgeInsets.only(top: 8),
                          child: FilledButton.icon(
                            onPressed: busy ? null : _start,
                            icon: const Icon(Icons.two_wheeler),
                            label: const Text('Cả đoàn xuất phát'),
                          ),
                        ),
                      const SectionLabel('Thành viên'),
                      for (final member in members)
                        _MemberTile(
                          member: member,
                          straggler: stragglers.contains(member),
                          now: now,
                          isMe: member['userId'] == myUserId,
                          onRemove:
                              isLeader &&
                                  !closed &&
                                  !GroupRules.isLeader(member)
                              ? () => _remove(member)
                              : null,
                        ),
                    ],
                  ),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }

  Widget _shareLocationCard(TripRuntime? runtime) {
    if (runtime == null || !runtime.isTracking) {
      return const Card(
        child: ListTile(
          leading: Icon(Icons.location_off_outlined),
          title: Text('Bạn chưa chia sẻ vị trí'),
          subtitle: Text(
            'Bắt đầu một chuyến đi rồi quay lại đây để cả đoàn thấy vị trí của bạn.',
          ),
        ),
      );
    }
    final attached = runtime.tripGroupId == widget.groupId;
    return Card(
      color: attached ? RoadMateColors.primarySoft : null,
      child: SwitchListTile(
        value: attached,
        onChanged: busy ? null : (_) => _toggleShareLocation(attached),
        secondary: Icon(
          attached ? Icons.share_location : Icons.location_searching,
          color: attached ? RoadMateColors.primaryDeep : null,
        ),
        title: Text(
          'Chia sẻ vị trí chuyến đang đi',
          style: TextStyle(color: attached ? RoadMateColors.ink : null),
        ),
        subtitle: Text(
          attached
              ? 'Vị trí và pin được cập nhật khi có kết nối'
              : 'Bật để cả đoàn thấy vị trí của bạn trên bản đồ',
          style: TextStyle(
            color: attached
                ? Theme.of(context).colorScheme.onSurfaceVariant
                : null,
          ),
        ),
      ),
    );
  }
}

/// Lets the leader pick the departure time (null keeps it unset).
Future<DateTime?> pickDepartTime(
  BuildContext context,
  DateTime? current,
) async {
  final now = DateTime.now();
  final initial = current != null && current.isAfter(now)
      ? current
      : now.add(const Duration(hours: 1));
  final date = await showDatePicker(
    context: context,
    initialDate: initial,
    firstDate: DateTime(now.year, now.month, now.day),
    lastDate: now.add(const Duration(days: 60)),
    helpText: 'Ngày xuất phát',
  );
  if (date == null || !context.mounted) return current;
  final time = await showTimePicker(
    context: context,
    initialTime: TimeOfDay.fromDateTime(initial),
    helpText: 'Giờ xuất phát',
  );
  if (time == null) return current;
  return DateTime(date.year, date.month, date.day, time.hour, time.minute);
}

class _StragglerBanner extends StatelessWidget {
  const _StragglerBanner({
    required this.member,
    required this.now,
    required this.count,
  });
  final int count;
  final Map<String, dynamic> member;
  final DateTime now;

  @override
  Widget build(BuildContext context) {
    final distance = (member['distanceToLeaderMeters'] as num?)?.toInt();
    return Material(
      color: RoadMateColors.amber,
      child: ListTile(
        dense: true,
        leading: const Icon(
          Icons.warning_amber_rounded,
          color: RoadMateColors.ink,
        ),
        title: Text(
          count > 1
              ? '$count người cách trưởng đoàn hơn 2 km'
              : '${member['name']} cách trưởng đoàn hơn 2 km',
          maxLines: 1,
          overflow: TextOverflow.ellipsis,
          style: const TextStyle(
            fontWeight: FontWeight.w800,
            color: RoadMateColors.ink,
          ),
        ),
        subtitle: Text(
          "${member['name']} · ${formatDistance(distance)} · "
          '${formatAgo(GroupRules.locationTime(member), now)}',
          maxLines: 1,
          overflow: TextOverflow.ellipsis,
          style: const TextStyle(color: RoadMateColors.ink),
        ),
      ),
    );
  }
}

class _MemberTile extends StatelessWidget {
  const _MemberTile({
    required this.member,
    required this.straggler,
    required this.now,
    required this.isMe,
    this.onRemove,
  });
  final Map<String, dynamic> member;
  final DateTime now;
  final bool straggler;
  final bool isMe;
  final VoidCallback? onRemove;

  @override
  Widget build(BuildContext context) {
    final leader = GroupRules.isLeader(member);

    final distance = (member['distanceToLeaderMeters'] as num?)?.toInt();
    final battery = (member['battery'] as num?)?.toInt();
    final updated = GroupRules.locationTime(member);
    final name = '${member['name']}${isMe ? ' (bạn)' : ''}';
    final detail = !GroupRules.hasLocation(member)
        ? 'Chưa chia sẻ vị trí'
        : leader
        ? 'Dẫn đầu · cập nhật ${formatAgo(updated, now)}'
        : 'Cách trưởng đoàn ${formatDistance(distance)} · ${formatAgo(updated, now)}';
    return ListTile(
      contentPadding: EdgeInsets.zero,
      leading: Stack(
        clipBehavior: Clip.none,
        children: [
          InitialAvatar(
            member['name'] as String?,
            color: straggler ? RoadMateColors.amber : null,
          ),
          if (leader)
            const Positioned(
              right: -4,
              top: -6,
              child: Icon(
                Icons.stars,
                size: 16,
                color: RoadMateColors.rideHeader,
              ),
            ),
        ],
      ),
      title: Text(
        leader ? '$name · trưởng đoàn' : name,
        style: const TextStyle(fontWeight: FontWeight.w700),
      ),
      subtitle: Text(
        detail,
        style: TextStyle(
          color: straggler ? RoadMateColors.warningText(context) : null,
        ),
      ),
      trailing: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          if (battery != null)
            Chip(
              visualDensity: VisualDensity.compact,
              label: Text('$battery%'),
              avatar: Icon(
                battery <= 20 ? Icons.battery_alert : Icons.battery_std,
                size: 16,
                color: battery <= 20 ? RoadMateColors.danger : null,
              ),
            ),
          if (onRemove != null)
            IconButton(
              tooltip: 'Xoá khỏi nhóm',
              onPressed: onRemove,
              icon: const Icon(Icons.person_remove_outlined),
            ),
        ],
      ),
    );
  }
}

class _GroupMap extends StatefulWidget {
  _GroupMap({
    required this.members,
    required this.distant,
    required this.meeting,
    required this.route,
    required this.destination,
    required this.stops,
    required this.me,
    required this.myUserId,
    required this.now,
  });
  final List<Map<String, dynamic>> members, distant;
  final LatLng? meeting, destination;
  final List<LatLng> route, stops;
  final LatLng? me;
  final String? myUserId;
  final DateTime now;

  late final located = members
      .where(
        (m) =>
            (me == null || m['userId'] != myUserId) &&
            GroupRules.isVisible(m, now),
      )
      .toList();

  late final points = [
    for (final member in located) _coordinate(member),
    ?meeting,
    ...stops,
    ?destination,
    ...route,
    ?me,
  ];

  CameraFit? get fit {
    final coordinates = points;
    if (coordinates.length < 2) return null;
    return CameraFit.coordinates(
      coordinates: coordinates,
      padding: const EdgeInsets.all(32),
      maxZoom: 16,
    );
  }

  @override
  State<_GroupMap> createState() => _GroupMapState();
}

class _GroupMapState extends State<_GroupMap> {
  final _controller = MapController();
  bool _exploring = false;

  @override
  void didUpdateWidget(_GroupMap oldWidget) {
    super.didUpdateWidget(oldWidget);
    // Keep the mounted layer when a route arrives or a rider joins. A new
    // destination or meeting point starts a new view even after a manual pan.
    final newPlan =
        oldWidget.meeting != widget.meeting ||
        oldWidget.destination != widget.destination;
    if (newPlan) _exploring = false;
    final changed =
        newPlan ||
        oldWidget.route != widget.route ||
        oldWidget.points.length != widget.points.length;
    if (_exploring || !changed) return;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted || _exploring) return;
      final fit = widget.fit;
      if (fit != null) {
        _controller.fitCamera(fit);
      } else {
        _controller.move(widget.points.firstOrNull ?? defaultMapCenter, 14);
      }
    });
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final located = widget.located;
    return FlutterMap(
      mapController: _controller,
      options: MapOptions(
        initialCenter: widget.points.firstOrNull ?? defaultMapCenter,
        initialZoom: 14,
        initialCameraFit: widget.fit,
        onPositionChanged: (_, gesture) {
          if (gesture) _exploring = true;
        },
      ),
      children: [
        const _MapSurface(),
        if (widget.route.length > 1)
          PolylineLayer(
            polylines: [
              Polyline(
                points: widget.route,
                strokeWidth: 5,
                color: const Color(0xff1867f6),
              ),
            ],
          ),
        MarkerLayer(
          markers: [
            if (widget.destination case final destination?)
              Marker(
                point: destination,
                width: 36,
                height: 36,
                child: const Icon(
                  Icons.location_on,
                  color: RoadMateColors.danger,
                  size: 36,
                ),
              ),
            for (var i = 0; i < widget.stops.length; i++)
              Marker(
                point: widget.stops[i],
                child: MapPin(label: '${i + 1}', color: RoadMateColors.violet),
              ),
            if (widget.meeting case final meeting?)
              Marker(
                point: meeting,
                width: 36,
                height: 36,
                child: const Icon(
                  Icons.flag_circle,
                  color: RoadMateColors.violet,
                  size: 36,
                ),
              ),
            if (widget.me case final me?)
              Marker(
                point: me,
                width: 36,
                height: 36,
                child: const MapPin(label: 'Bạn', color: RoadMateColors.sky),
              ),
            for (final member in located)
              Marker(
                point: _coordinate(member),
                width: 44,
                height: 44,
                child: _RiderMarker(
                  name: member['name'] as String?,
                  leader: GroupRules.isLeader(member),
                  straggler: widget.distant.contains(member),
                  stale: !GroupRules.isFresh(member, widget.now),
                  isMe: member['userId'] == widget.myUserId,
                ),
              ),
          ],
        ),
        const _MapCredit(),
      ],
    );
  }
}

class _RiderMarker extends StatelessWidget {
  const _RiderMarker({
    required this.name,
    required this.leader,
    required this.straggler,
    required this.stale,
    required this.isMe,
  });
  final String? name;
  final bool leader;
  final bool straggler;
  final bool stale;
  final bool isMe;

  @override
  Widget build(BuildContext context) {
    final color = stale
        ? Colors.blueGrey
        : straggler
        ? RoadMateColors.amber
        : isMe
        ? RoadMateColors.sky
        : leader
        ? RoadMateColors.primaryDeep
        : RoadMateColors.violet;
    return Opacity(
      opacity: stale ? 0.5 : 1,
      child: Stack(
        clipBehavior: Clip.none,
        children: [
          Container(
            alignment: Alignment.center,
            decoration: BoxDecoration(
              color: color,
              shape: BoxShape.circle,
              border: Border.all(color: Colors.white, width: 3),
              boxShadow: const [
                BoxShadow(blurRadius: 6, color: Colors.black26),
              ],
            ),
            child: Text(
              InitialAvatar.initials(name),
              style: const TextStyle(
                color: Colors.white,
                fontWeight: FontWeight.w800,
              ),
            ),
          ),
          if (leader)
            const Positioned(
              right: -2,
              top: -10,
              child: Icon(
                Icons.stars,
                size: 18,
                color: RoadMateColors.rideHeader,
              ),
            ),
        ],
      ),
    );
  }
}
