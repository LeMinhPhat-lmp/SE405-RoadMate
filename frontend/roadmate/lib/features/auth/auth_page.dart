part of '../../main.dart';

class AuthPage extends StatefulWidget {
  const AuthPage({required this.api, required this.onRegistration, super.key});
  final RoadMateApi api;
  final void Function(String email, String? name) onRegistration;

  @override
  State<AuthPage> createState() => _AuthPageState();
}

class _AuthPageState extends State<AuthPage> {
  final email = TextEditingController();
  final password = TextEditingController();
  final name = TextEditingController();
  bool registering = false;
  bool revealPassword = false;
  bool loading = false;
  bool acceptedTerms = false;
  String? error;

  @override
  void dispose() {
    email.dispose();
    password.dispose();
    name.dispose();
    super.dispose();
  }

  Future<void> submit() async {
    if (loading) return;
    final emailValue = email.text.trim();
    final passwordValue = password.text;
    final minLength = registering ? 8 : 6;
    if (emailValue.isEmpty || passwordValue.length < minLength) {
      setState(
        () => error = 'Nhập email và mật khẩu ít nhất $minLength ký tự.',
      );
      return;
    }
    if (registering && name.text.trim().isEmpty) {
      setState(() => error = 'Nhập họ và tên của bạn.');
      return;
    }
    if (registering && !acceptedTerms) {
      setState(() => error = 'Bạn cần đồng ý với điều khoản sử dụng.');
      return;
    }

    setState(() {
      loading = true;
      error = null;
    });
    try {
      final auth = FirebaseAuth.instance;
      if (registering) {
        // authStateChanges may fire before createUser returns. Capture the
        // text before the form and its controllers can be disposed.
        final enteredName = name.text.trim();
        final notify = widget.onRegistration;
        notify(emailValue, enteredName);
        try {
          final result = await auth.createUserWithEmailAndPassword(
            email: emailValue,
            password: passwordValue,
          );
          await result.user?.updateDisplayName(enteredName);
        } on Object {
          notify(emailValue, null);
          rethrow;
        }
      } else {
        await auth.signInWithEmailAndPassword(
          email: emailValue,
          password: passwordValue,
        );
      }
    } on FirebaseAuthException catch (exception) {
      if (mounted) setState(() => error = exception.message ?? exception.code);
    } on Object catch (exception) {
      if (mounted) setState(() => error = exception.toString());
    } finally {
      if (mounted) setState(() => loading = false);
    }
  }

  Future<void> resetPassword() async {
    if (loading) return;
    final emailValue = email.text.trim();
    if (emailValue.isEmpty) {
      setState(() => error = 'Nhập email để nhận link đặt lại mật khẩu.');
      return;
    }
    try {
      await FirebaseAuth.instance.sendPasswordResetEmail(email: emailValue);
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text('Đã gửi link đặt lại mật khẩu tới $emailValue'),
          ),
        );
      }
    } on FirebaseAuthException catch (exception) {
      if (mounted) setState(() => error = exception.message ?? exception.code);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    body: SafeArea(
      child: Center(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 420),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                const _JourneyBanner(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Icon(
                        Icons.navigation_rounded,
                        color: Color(0xffb9f5aa),
                        size: 32,
                      ),
                      SizedBox(height: 10),
                      Text(
                        'RoadMate',
                        style: TextStyle(
                          color: Colors.white,
                          fontSize: 25,
                          fontWeight: FontWeight.w800,
                          letterSpacing: -.5,
                        ),
                      ),
                    ],
                  ),
                ),
                const SizedBox(height: 20),
                Text(
                  registering ? 'Tạo tài khoản' : 'Chào mừng trở lại',
                  style: const TextStyle(
                    fontSize: 28,
                    fontWeight: FontWeight.w800,
                  ),
                ),
                const SizedBox(height: 6),
                Text(
                  registering
                      ? 'Chỉ mất 1 phút để sẵn sàng lên đường'
                      : 'Đăng nhập để tiếp tục hành trình của bạn',
                  style: TextStyle(
                    color: Theme.of(context).colorScheme.onSurfaceVariant,
                  ),
                ),
                const SizedBox(height: 28),
                if (registering)
                  TextField(
                    controller: name,
                    maxLength: 200,
                    textInputAction: TextInputAction.next,
                    textCapitalization: TextCapitalization.words,
                    decoration: const InputDecoration(
                      prefixIcon: Icon(Icons.person_outline),
                      labelText: 'Họ và tên',
                    ),
                  ),
                if (registering) const SizedBox(height: 12),
                TextField(
                  controller: email,
                  keyboardType: TextInputType.emailAddress,
                  textInputAction: TextInputAction.next,
                  decoration: const InputDecoration(
                    prefixIcon: Icon(Icons.mail_outline),
                    labelText: 'Email',
                  ),
                ),
                const SizedBox(height: 12),
                TextField(
                  controller: password,
                  obscureText: !revealPassword,
                  enableSuggestions: false,
                  autocorrect: false,
                  onSubmitted: (_) => submit(),
                  decoration: InputDecoration(
                    prefixIcon: const Icon(Icons.lock_outline),
                    labelText: 'Mật khẩu',
                    suffixIcon: IconButton(
                      tooltip: revealPassword ? 'Ẩn mật khẩu' : 'Hiện mật khẩu',
                      icon: Icon(
                        revealPassword
                            ? Icons.visibility_off_outlined
                            : Icons.visibility_outlined,
                      ),
                      onPressed: () =>
                          setState(() => revealPassword = !revealPassword),
                    ),
                    helperText: registering ? 'Ít nhất 8 ký tự' : null,
                  ),
                ),
                if (!registering)
                  Align(
                    alignment: Alignment.centerRight,
                    child: TextButton(
                      onPressed: loading ? null : resetPassword,
                      child: const Text('Quên mật khẩu?'),
                    ),
                  ),
                if (registering)
                  CheckboxListTile(
                    value: acceptedTerms,
                    contentPadding: EdgeInsets.zero,
                    controlAffinity: ListTileControlAffinity.leading,
                    onChanged: (value) =>
                        setState(() => acceptedTerms = value ?? false),
                    title: const Text(
                      'Tôi đồng ý với Điều khoản sử dụng và hiểu rằng RoadMate '
                      'không thay thế dịch vụ cứu hộ chuyên nghiệp.',
                      style: TextStyle(fontSize: 13),
                    ),
                  ),
                if (error != null) ...[
                  const SizedBox(height: 12),
                  ErrorBanner(error!),
                ],
                const SizedBox(height: 20),
                FilledButton(
                  onPressed: loading ? null : submit,
                  child: Text(
                    loading
                        ? 'Vui lòng chờ...'
                        : registering
                        ? 'Tạo tài khoản'
                        : 'Đăng nhập',
                  ),
                ),
                TextButton(
                  onPressed: loading
                      ? null
                      : () => setState(() {
                          registering = !registering;
                          revealPassword = false;
                          error = null;
                        }),
                  child: Text(
                    registering
                        ? 'Đã có tài khoản? Đăng nhập'
                        : 'Chưa có tài khoản? Đăng ký',
                  ),
                ),
                if (!registering)
                  OutlinedButton.icon(
                    onPressed: () => Navigator.of(context).push<void>(
                      MaterialPageRoute(
                        builder: (_) => SharedTripPage(api: widget.api),
                      ),
                    ),
                    icon: const Icon(Icons.share_location),
                    label: const Text('Theo dõi bằng liên kết'),
                  ),
              ],
            ),
          ),
        ),
      ),
    ),
  );
}
