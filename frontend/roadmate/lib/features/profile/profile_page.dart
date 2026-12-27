part of '../../main.dart';

/// Rider identity and private account controls.
class ProfilePage extends StatefulWidget {
  const ProfilePage({required this.api, this.runtime, this.refresh, super.key});
  final RoadMateApi api;
  final TripRuntime? runtime;
  final ValueListenable<int>? refresh;

  @override
  State<ProfilePage> createState() => _ProfilePageState();
}

class _ProfilePageState extends State<ProfilePage>
    with RefreshableTab<ProfilePage> {
  @override
  ValueListenable<int>? get refreshSignal => widget.refresh;

  bool signingOut = false;
  final _privateSection = GlobalKey();
  late Future<_Json?> _publicData;
  Future<_Json?> _publicProfile(String? id) async {
    if (id == null) return null;
    try {
      final result = await widget.api._request('GET', '/users/$id');
      return result is _Json ? result['stats'] as _Json? : null;
    } catch (_) {
      return null;
    }
  }

  Future<void> _signOut() async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialog) => AlertDialog(
        title: const Text('Đăng xuất?'),
        content: Text(
          widget.runtime?.activeTripId != null
              ? 'Chuyến đi vẫn đang diễn ra. Đăng xuất sẽ dừng theo dõi vị trí trên thiết bị này.'
              : 'Bạn muốn đăng xuất khỏi RoadMate?',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialog, false),
            child: const Text('Hủy'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(dialog, true),
            child: const Text('Đăng xuất'),
          ),
        ],
      ),
    );
    if (!mounted || confirmed != true) return;
    setState(() => signingOut = true);
    try {
      await widget.runtime?.stopTracking();
      await FirebaseAuth.instance.signOut();
    } on Object {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(
            content: Text('Không thể đăng xuất. Vui lòng thử lại.'),
          ),
        );
      }
    } finally {
      if (mounted) setState(() => signingOut = false);
    }
  }

  late Future<(Map<String, dynamic>, List<Map<String, dynamic>>)> data =
      _load();

  Future<(Map<String, dynamic>, List<Map<String, dynamic>>)> _load() async {
    final results = await Future.wait([
      widget.api.getMe(),
      widget.api.getContacts(),
    ]);
    final me = results[0] as Map<String, dynamic>;
    final id = me['id'] as String?;
    final phone = id == null
        ? null
        : (await SharedPreferences.getInstance()).getString(_phoneKey(id));
    _publicData = _publicProfile(id);
    return (
      {...me, 'devicePhone': phone},
      results[1] as List<Map<String, dynamic>>,
    );
  }

  @override
  void reload() => setState(() {
    data = _load();
  });

  Future<void> _open(Widget page) async {
    await Navigator.push(context, MaterialPageRoute(builder: (_) => page));
    if (mounted) reload();
  }

  @override
  Widget build(BuildContext context) => RefreshIndicator(
    onRefresh: () async => reload(),
    child: FutureBuilder<(Map<String, dynamic>, List<Map<String, dynamic>>)>(
      future: data,
      builder: (context, snapshot) {
        final me = snapshot.data?.$1 ?? const <String, dynamic>{};
        final localPhone = me['devicePhone'] as String?;
        final phone = localPhone ?? me['phone'] as String?;
        final name = profileName(me);
        final contacts = snapshot.data?.$2 ?? const <Map<String, dynamic>>[];
        return FutureBuilder<_Json?>(
          future: snapshot.hasData ? _publicData : null,
          builder: (context, public) {
            final stats = public.data;
            return SingleChildScrollView(
              physics: const AlwaysScrollableScrollPhysics(),
              padding: const EdgeInsets.all(20),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  if (snapshot.connectionState == ConnectionState.waiting)
                    const LinearProgressIndicator(),
                  if (snapshot.hasError) ErrorBanner(snapshot.error.toString()),
                  Row(
                    children: [
                      const Flexible(
                        child: Text(
                          'Hồ sơ',
                          style: TextStyle(
                            fontSize: 26,
                            fontWeight: FontWeight.w800,
                          ),
                        ),
                      ),
                      if (me['id'] != null)
                        Expanded(
                          flex: 2,
                          child: Align(
                            alignment: Alignment.centerRight,
                            child: TextButton.icon(
                              onPressed: () =>
                                  _open(_RiderProfile(widget.api, me['id'])),
                              icon: const Icon(Icons.public),
                              label: const Text('Hồ sơ công khai'),
                            ),
                          ),
                        ),
                      IconButton(
                        tooltip: 'Tài khoản và an toàn',
                        icon: const Icon(Icons.settings_outlined),
                        onPressed: () {
                          final target = _privateSection.currentContext;
                          if (target != null) {
                            Scrollable.ensureVisible(
                              target,
                              duration: MediaQuery.disableAnimationsOf(context)
                                  ? Duration.zero
                                  : const Duration(milliseconds: 260),
                              curve: Curves.easeOut,
                            );
                          }
                        },
                      ),
                    ],
                  ),
                  const SizedBox(height: 6),
                  Card(
                    clipBehavior: Clip.antiAlias,
                    child: Column(
                      children: [
                        SizedBox(
                          height: 126,
                          child: Stack(
                            fit: StackFit.expand,
                            children: [
                              const _Landscape(scene: _Scene.coast),
                              const DecoratedBox(
                                decoration: BoxDecoration(
                                  gradient: LinearGradient(
                                    colors: [
                                      Color(0xef073932),
                                      Color(0xcc073932),
                                      Colors.transparent,
                                    ],
                                    stops: [0, .48, 1],
                                  ),
                                ),
                              ),
                              Padding(
                                padding: const EdgeInsets.symmetric(
                                  horizontal: 14,
                                ),
                                child: Row(
                                  children: [
                                    if (snapshot.hasData)
                                      EditableAvatar(
                                        api: widget.api,
                                        name: name,
                                        url: me['avatarUrl'],
                                        onChanged: (value) => setState(
                                          () => me['avatarUrl'] = value,
                                        ),
                                      )
                                    else
                                      InitialAvatar(name, radius: 28),
                                    const SizedBox(width: 12),
                                    Expanded(
                                      child: Column(
                                        mainAxisSize: MainAxisSize.min,
                                        crossAxisAlignment:
                                            CrossAxisAlignment.start,
                                        children: [
                                          Flexible(
                                            child: Text(
                                              name,
                                              maxLines: 2,
                                              overflow: TextOverflow.ellipsis,
                                              style: const TextStyle(
                                                color: Colors.white,
                                                fontSize: 20,
                                                fontWeight: FontWeight.w800,
                                              ),
                                            ),
                                          ),
                                          Text(
                                            me['vehicleType'] ?? 'RoadMate',
                                            maxLines: 1,
                                            overflow: TextOverflow.ellipsis,
                                            style: const TextStyle(
                                              color: Colors.white,
                                            ),
                                          ),
                                        ],
                                      ),
                                    ),
                                    IconButton.filledTonal(
                                      tooltip: 'Sửa hồ sơ',
                                      icon: const Icon(Icons.edit_outlined),
                                      onPressed: snapshot.hasData
                                          ? () => _open(
                                              PersonalInfoPage(
                                                api: widget.api,
                                                me: me,
                                              ),
                                            )
                                          : null,
                                    ),
                                  ],
                                ),
                              ),
                            ],
                          ),
                        ),
                        if (stats != null)
                          Padding(
                            padding: const EdgeInsets.symmetric(vertical: 16),
                            child: Column(
                              children: [
                                _RiderStats(stats),
                                const SizedBox(height: 10),
                                Text(
                                  _milestone(stats),
                                  textAlign: TextAlign.center,
                                  style: Theme.of(context).textTheme.labelLarge,
                                ),
                              ],
                            ),
                          ),
                      ],
                    ),
                  ),
                  if (widget.runtime != null) ...[
                    const SizedBox(height: 10),
                    Row(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        for (final (icon, label, page) in [
                          (
                            Icons.route_outlined,
                            'Chuyến đi',
                            _Library(widget.api, widget.runtime!, false),
                          ),
                          (
                            Icons.book_outlined,
                            'Nhật ký',
                            _Library(widget.api, widget.runtime!, true),
                          ),
                          (
                            Icons.bookmark_outline,
                            'Đã lưu',
                            CommunityPage(
                              api: widget.api,
                              runtime: widget.runtime,
                              saved: true,
                            ),
                          ),
                        ])
                          Expanded(
                            child: InkWell(
                              borderRadius: BorderRadius.circular(14),
                              onTap: () => _open(page),
                              child: Padding(
                                padding: const EdgeInsets.symmetric(
                                  vertical: 8,
                                ),
                                child: Column(
                                  children: [
                                    _IconTile(icon),
                                    const SizedBox(height: 6),
                                    Text(
                                      label,
                                      textAlign: TextAlign.center,
                                      style: Theme.of(context)
                                          .textTheme
                                          .labelLarge,
                                    ),
                                  ],
                                ),
                              ),
                            ),
                          ),
                      ],
                    ),
                  ],
                  if (me['id'] != null && (stats?['publicTripCount'] ?? 0) > 0)
                    _PublishedAlbums(
                      widget.api,
                      me['id'],
                      key: ObjectKey(data),
                    ),
                  SectionLabel('Tài khoản riêng tư', key: _privateSection),
                  Card(
                    child: ListTile(
                      leading: const _IconTile(Icons.person_outline),
                      title: const Text('Thông tin cá nhân'),
                      subtitle: Text(
                        phone == null || phone.isEmpty
                            ? 'Thêm số điện thoại'
                            : localPhone == null
                            ? phone
                            : '$phone · Chỉ trên thiết bị này',
                      ),
                      trailing: const Icon(Icons.chevron_right),
                      onTap: snapshot.hasData
                          ? () =>
                                _open(PersonalInfoPage(api: widget.api, me: me))
                          : null,
                    ),
                  ),
                  const SectionLabel('An toàn'),
                  Card(
                    child: Column(
                      children: [
                        ListTile(
                          leading: const _IconTile(
                            Icons.contact_phone_outlined,
                          ),
                          title: const Text('Liên hệ khẩn cấp'),
                          subtitle: Text(
                            '${contacts.length}/${ContactsPage.maxContacts} người'
                            '${contacts.isEmpty ? '' : ' · ${contacts.map((c) => c['name']).join(', ')}'}',
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                          ),
                          trailing: const Icon(Icons.chevron_right),
                          onTap: () => _open(
                            ContactsPage(api: widget.api, showBack: true),
                          ),
                        ),
                        ListTile(
                          leading: const _IconTile(
                            Icons.medical_information_outlined,
                          ),
                          title: const Text('Thông tin y tế & xe'),
                          subtitle: const Text('Nhóm máu, dị ứng, biển số'),
                          trailing: const Icon(Icons.chevron_right),
                          onTap: snapshot.hasData
                              ? () => _open(
                                  MedicalInfoPage(api: widget.api, me: me),
                                )
                              : null,
                        ),
                        ListTile(
                          leading: const _IconTile(Icons.tune),
                          title: const Text('Ngưỡng cảnh báo & cài đặt'),
                          subtitle: Text(
                            'Dừng ${me['idleMinutes'] ?? 15}p · độ nhạy '
                            '${crashSensitivityLabel(me['crashSensitivity'] as String?)}',
                          ),
                          trailing: const Icon(Icons.chevron_right),
                          onTap: snapshot.hasData
                              ? () => _open(
                                  SettingsPage(
                                    api: widget.api,
                                    runtime: widget.runtime,
                                    me: me,
                                  ),
                                )
                              : null,
                        ),
                        if (!kIsWeb && (Platform.isAndroid || Platform.isIOS))
                          ListTile(
                            leading: const _IconTile(
                              Icons.monitor_heart_outlined,
                            ),
                            title: const Text('Cảm biến trực tiếp'),
                            subtitle: const Text(
                              'Thử phát hiện va chạm, không gửi SOS',
                            ),
                            trailing: const Icon(Icons.chevron_right),
                            onTap: () => Navigator.of(context).push(
                              MaterialPageRoute<void>(
                                builder: (_) => SensorMonitorPage(
                                  runtime: widget.runtime,
                                  sensitivity:
                                      me['crashSensitivity'] as String?,
                                ),
                              ),
                            ),
                          ),
                        if (widget.runtime != null)
                          ListTile(
                            leading: const _IconTile(Icons.bug_report_outlined),
                            title: const Text('Debug Simulator'),
                            subtitle: const Text(
                              'Giả lập va chạm, dừng lâu… để demo',
                            ),
                            trailing: const Icon(Icons.chevron_right),
                            onTap: () => _open(
                              DebugSimulatorPage(
                                api: widget.api,
                                runtime: widget.runtime!,
                              ),
                            ),
                          ),
                        if (widget.runtime != null)
                          ListTile(
                            leading: const _IconTile(
                              Icons.emergency_outlined,
                              color: RoadMateColors.danger,
                            ),
                            title: const Text('SOS khẩn cấp'),
                            subtitle: const Text(
                              'Giữ 3 giây · gọi 115 / 113 / 112',
                            ),
                            trailing: const Icon(Icons.chevron_right),
                            onTap: () =>
                                Navigator.of(context)
                                    .push(SosPage.route(widget.runtime!)),
                          ),
                        if (FirebaseBridge.available)
                          ListTile(
                            leading: const _IconTile(
                              Icons.logout,
                              color: RoadMateColors.danger,
                            ),
                            title: const Text(
                              'Đăng xuất',
                              style: TextStyle(color: RoadMateColors.danger),
                            ),
                            onTap: signingOut ? null : _signOut,
                          ),
                      ],
                    ),
                  ),
                  const SizedBox(height: 12),
                  Text(
                    'RoadMate là sản phẩm học tập, không thay thế dịch vụ cứu hộ '
                    'chuyên nghiệp. Hãy chủ động gọi cấp cứu khi có sự cố nghiêm trọng.',
                    style: TextStyle(
                      color: Theme.of(context).colorScheme.onSurfaceVariant,
                      fontSize: 12,
                    ),
                  ),
                ],
              ),
            );
          },
        );
      },
    ),
  );
}

String _milestone(_Json stats) {
  final km = asDouble(stats['totalPublicDistanceKm']) ?? 0;
  final count = stats['publicTripCount'] ?? 0;
  if (km >= 1000) return 'Đã vượt mốc ${(km ~/ 1000) * 1000} km công khai';
  if (km >= 100) return 'Đã vượt mốc 100 km công khai';
  if (count > 0) return 'Đã chia sẻ chuyến đi đầu tiên';
  return 'Chia sẻ chuyến đi để ghi dấu cột mốc đầu tiên';
}

class _PublishedAlbums extends StatefulWidget {
  const _PublishedAlbums(this.api, this.id, {super.key});
  final RoadMateApi api;
  final String id;
  @override
  State<_PublishedAlbums> createState() => _PublishedAlbumsState();
}

class _PublishedAlbumsState extends State<_PublishedAlbums> {
  late final albums = widget.api._request(
    'GET',
    '/users/${widget.id}/trips?limit=4',
  );
  @override
  Widget build(BuildContext context) => FutureBuilder(
    future: albums,
    builder: (context, s) {
      final items = _rows(s.data?['items']);
      if (items.isEmpty) return const SizedBox.shrink();
      return Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const SectionLabel('Bài đăng gần đây'),
          _AlbumGrid(
            items,
            (trip) => _open(context, _PublicTrip(widget.api, trip['id'])),
          ),
        ],
      );
    },
  );
}
