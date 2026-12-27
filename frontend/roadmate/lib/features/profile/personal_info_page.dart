part of '../../main.dart';

String _phoneKey(String id) => 'profile_phone_$id';

String _editableName(Map<String, dynamic> me) {
  final name = (me['name'] as String?)?.trim() ?? '';
  final email = (me['email'] as String?)?.trim() ?? '';
  if (name.isNotEmpty && name.toLowerCase() != email.toLowerCase()) return name;
  return '';
}

String profileName(Map<String, dynamic> me) {
  final name = _editableName(me);
  return name.isEmpty ? 'Người dùng RoadMate' : name;
}

class PersonalInfoPage extends StatefulWidget {
  const PersonalInfoPage({required this.api, required this.me, super.key});
  final RoadMateApi api;
  final Map<String, dynamic> me;

  @override
  State<PersonalInfoPage> createState() => _PersonalInfoPageState();
}

class _PersonalInfoPageState extends State<PersonalInfoPage> {
  late final name = TextEditingController(text: _editableName(widget.me));
  late final phone = TextEditingController(
    text: widget.me['devicePhone'] as String?,
  );
  bool saving = false;
  late String avatar = widget.me['avatarUrl'] ?? '';
  String? error;

  @override
  void dispose() {
    name.dispose();
    phone.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    final id = widget.me['id'] as String?;
    final number = phone.text.replaceAll(RegExp(r'[\s.\-]'), '');
    final displayName = name.text.trim();
    if (id == null || id.isEmpty) {
      setState(
        () => error = 'Không xác định được tài khoản. Hãy tải lại hồ sơ.',
      );
      return;
    }
    if (number.isNotEmpty && !RegExp(r'^(\+?84|0)\d{9,10}$').hasMatch(number)) {
      setState(() => error = 'Nhập số điện thoại Việt Nam hợp lệ.');
      return;
    }
    setState(() {
      saving = true;
      error = null;
    });
    try {
      final changed =
          displayName.isNotEmpty && displayName != widget.me['name'];
      final avatarChanged = avatar != (widget.me['avatarUrl'] ?? '');
      if (avatarChanged &&
          avatar.isNotEmpty &&
          Uri.tryParse(avatar)?.scheme != 'https') {
        throw 'Ảnh đại diện cần liên kết HTTPS.';
      }
      if (changed || avatarChanged) {
        await widget.api.updateMe(
          name: changed ? displayName : null,
          avatarUrl: avatarChanged ? avatar : null,
        );
        if (changed && FirebaseBridge.available) {
          await FirebaseAuth.instance.currentUser?.updateDisplayName(
            displayName,
          );
        }
      }
      final prefs = await SharedPreferences.getInstance();
      final key = _phoneKey(id);
      final saved = number.isEmpty
          ? await prefs.remove(key)
          : await prefs.setString(key, number);
      if (!saved) throw Exception('Không lưu được số điện thoại.');
      if (mounted) Navigator.pop(context);
    } on Object catch (e) {
      if (mounted) setState(() => error = '$e');
    } finally {
      if (mounted) setState(() => saving = false);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Thông tin cá nhân')),
    body: ListView(
      padding: const EdgeInsets.all(20),
      children: [
        Center(child: InitialAvatar(name.text, radius: 40)),
        const SizedBox(height: 20),
        TextField(
          controller: name,
          textCapitalization: TextCapitalization.words,
          maxLength: 200,
          decoration: const InputDecoration(labelText: 'Họ và tên'),
          onChanged: (_) => setState(() {}),
        ),
        ListTile(
          contentPadding: EdgeInsets.zero,
          title: const Text('Email'),
          subtitle: Text(
            widget.me['email'] as String? ?? 'Tài khoản phát triển',
          ),
        ),
        if (widget.me['phone'] != null)
          ListTile(
            contentPadding: EdgeInsets.zero,
            title: const Text('Số điện thoại tài khoản'),
            subtitle: Text(widget.me['phone'] as String),
          ),
        const SizedBox(height: 12),
        _field('Liên kết ảnh đại diện (HTTPS)', avatar, (v) => avatar = v),
        const SizedBox(height: 12),
        TextField(
          controller: phone,
          keyboardType: TextInputType.phone,
          decoration: const InputDecoration(
            labelText: 'Số điện thoại',
            prefixIcon: Icon(Icons.phone_outlined),
            helperMaxLines: 4,
            helperText: 'Chỉ lưu trên thiết bị này, chưa xác minh. Không dùng để nhận cảnh báo. Để trống để xoá.',
          ),
        ),
        const SizedBox(height: 12),
        if (error != null) ErrorBanner(error!),
        const SizedBox(height: 24),
        FilledButton(
          onPressed: saving ? null : _save,
          child: Text(saving ? 'Đang lưu…' : 'Lưu thông tin'),
        ),
      ],
    ),
  );
}
