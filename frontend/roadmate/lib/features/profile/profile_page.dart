part of '../../main.dart';

/// RM/31 – profile header with the rescue info, safety shortcuts and app
/// settings.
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
        return ListView(
          padding: const EdgeInsets.all(20),
          children: [
            if (snapshot.connectionState == ConnectionState.waiting)
              const LinearProgressIndicator(),
            if (snapshot.hasError) ErrorBanner(snapshot.error.toString()),
            Row(
              children: [
                const Expanded(
                  child: Text(
                    'Hồ sơ',
                    style: TextStyle(fontSize: 26, fontWeight: FontWeight.w800),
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
              ],
            ),
            const SizedBox(height: 6),
            Card(
              child: Padding(
                padding: const EdgeInsets.all(18),
                child: Column(
                  children: [
                    Row(
                      children: [
                        if (snapshot.hasData)
                          EditableAvatar(
                            api: widget.api,
                            name: name,
                            url: me['avatarUrl'],
                            onChanged: (value) =>
                                setState(() => me['avatarUrl'] = value),
                          )
                        else
                          InitialAvatar(name, radius: 28),
                        const SizedBox(width: 14),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(
                                name,
                                maxLines: 2,
                                overflow: TextOverflow.ellipsis,
                                style: const TextStyle(
                                  fontSize: 20,
                                  fontWeight: FontWeight.w800,
                                ),
                              ),
                              Text(
                                me['email'] as String? ??
                                    'Tài khoản phát triển',
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: TextStyle(
                                  color: Theme.of(context)
                                      .colorScheme
                                      .onSurfaceVariant,
                                ),
                              ),
                            ],
                          ),
                        ),
                        IconButton(
                          tooltip: 'Sửa hồ sơ',
                          icon: const Icon(Icons.edit_outlined),
                          onPressed: snapshot.hasData
                              ? () => _open(
                                  PersonalInfoPage(api: widget.api, me: me),
                                )
                              : null,
                        ),
                      ],
                    ),
                    const Divider(height: 28),
                    Row(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        _ProfileValue(me['bloodType'], 'Nhóm máu', flex: 4),
                        _ProfileValue(me['plateNumber'], 'Biển số', flex: 5),
                        _ProfileValue(
                          (me['vehicleType'] as String?)?.split(' · ').last,
                          'Xe',
                          flex: 4,
                        ),
                      ],
                    ),
                  ],
                ),
              ),
            ),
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
                    ? () => _open(PersonalInfoPage(api: widget.api, me: me))
                    : null,
              ),
            ),
            const SectionLabel('An toàn'),
            Card(
              child: Column(
                children: [
                  ListTile(
                    leading: const _IconTile(Icons.contact_phone_outlined),
                    title: const Text('Liên hệ khẩn cấp'),
                    subtitle: Text(
                      '${contacts.length}/${ContactsPage.maxContacts} người'
                      '${contacts.isEmpty ? '' : ' · ${contacts.map((c) => c['name']).join(', ')}'}',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                    ),
                    trailing: const Icon(Icons.chevron_right),
                    onTap: () =>
                        _open(ContactsPage(api: widget.api, showBack: true)),
                  ),
                  ListTile(
                    leading: const _IconTile(
                      Icons.medical_information_outlined,
                    ),
                    title: const Text('Thông tin y tế & xe'),
                    subtitle: const Text('Nhóm máu, dị ứng, biển số'),
                    trailing: const Icon(Icons.chevron_right),
                    onTap: snapshot.hasData
                        ? () => _open(MedicalInfoPage(api: widget.api, me: me))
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
                      leading: const _IconTile(Icons.monitor_heart_outlined),
                      title: const Text('Cảm biến trực tiếp'),
                      subtitle: const Text(
                        'Thử phát hiện va chạm, không gửi SOS',
                      ),
                      trailing: const Icon(Icons.chevron_right),
                      onTap: () => Navigator.of(context).push(
                        MaterialPageRoute<void>(
                          builder: (_) => SensorMonitorPage(
                            runtime: widget.runtime,
                            sensitivity: me['crashSensitivity'] as String?,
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
                      subtitle: const Text('Giữ 3 giây · gọi 115 / 113 / 112'),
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
        );
      },
    ),
  );
}

class _ProfileValue extends StatelessWidget {
  const _ProfileValue(this.value, this.label, {required this.flex});
  final String? value;
  final String label;
  final int flex;

  @override
  Widget build(BuildContext context) {
    final text = value?.trim().isNotEmpty == true ? value! : '--';
    return Expanded(
      flex: flex,
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 3),
        child: Column(
          children: [
            SizedBox(
              height: 32,
              child: Center(
                child: Tooltip(
                  message: text,
                  child: FittedBox(
                    fit: BoxFit.scaleDown,
                    child: Text(
                      text,
                      maxLines: 1,
                      style: const TextStyle(
                        fontSize: 17,
                        fontWeight: FontWeight.w800,
                      ),
                    ),
                  ),
                ),
              ),
            ),
            Text(
              label,
              textAlign: TextAlign.center,
              style: Theme.of(context).textTheme.bodySmall,
            ),
          ],
        ),
      ),
    );
  }
}
