part of '../main.dart';

/// Lets safety prompts (crash countdown, idle check) open from any screen.
final roadMateNavigatorKey = GlobalKey<NavigatorState>();

class RoadMateApp extends StatefulWidget {
  const RoadMateApp({required this.api, super.key});
  final RoadMateApi api;

  static final ValueNotifier<ThemeMode> themeMode = ValueNotifier(
    ThemeMode.system,
  );

  static Future<void> loadThemeMode() async {
    final prefs = await SharedPreferences.getInstance();
    themeMode.value = switch (prefs.getString('theme_mode')) {
      'dark' => ThemeMode.dark,
      'light' => ThemeMode.light,
      _ => ThemeMode.system,
    };
  }

  static Future<void> setThemeMode(ThemeMode mode) async {
    themeMode.value = mode;
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString('theme_mode', mode.name);
  }

  @override
  State<RoadMateApp> createState() => _RoadMateAppState();
}

class _RoadMateAppState extends State<RoadMateApp> {
  @override
  void dispose() {
    widget.api.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final trackingToken = trackingTokenFromUri(Uri.base);
    final home = isAckLink(Uri.base)
        ? AckPage(api: widget.api, link: Uri.base)
        : !trackingOnly && trackingToken == null
        ? ValueListenableBuilder<bool>(
            valueListenable: FirebaseBridge.availability,
            builder: (context, firebaseAvailable, _) {
              // Dev mode (no Firebase): still sync the dev user before any API call.
              if (!firebaseAvailable) {
                return AuthenticatedShell(api: widget.api);
              }
              return FirebaseAuthGate(api: widget.api);
            },
          )
        : SharedTripPage(api: widget.api, initialToken: trackingToken);

    return ValueListenableBuilder<ThemeMode>(
      valueListenable: RoadMateApp.themeMode,
      builder: (context, mode, _) => MaterialApp(
        title: 'RoadMate',
        debugShowCheckedModeBanner: false,
        navigatorKey: roadMateNavigatorKey,
        theme: RoadMateTheme.light(),
        darkTheme: RoadMateTheme.dark(),
        themeMode: mode,
        home: home,
      ),
    );
  }
}

class FirebaseAuthGate extends StatefulWidget {
  const FirebaseAuthGate({required this.api, super.key});
  final RoadMateApi api;

  @override
  State<FirebaseAuthGate> createState() => _FirebaseAuthGateState();
}

class _FirebaseAuthGateState extends State<FirebaseAuthGate> {
  String? pendingEmail, pendingName;
  late final changes = FirebaseAuth.instance.authStateChanges().map((user) {
    final name = user?.email?.toLowerCase() == pendingEmail
        ? pendingName
        : null;
    pendingEmail = pendingName = null;
    return (user, name);
  });

  @override
  Widget build(BuildContext context) => StreamBuilder<(User?, String?)>(
    stream: changes,
    builder: (context, snapshot) {
      if (snapshot.connectionState == ConnectionState.waiting) {
        return const Scaffold(body: Center(child: CircularProgressIndicator()));
      }
      final user = snapshot.data?.$1;
      return user == null
          ? AuthPage(
              api: widget.api,
              onRegistration: (email, name) {
                pendingEmail = email.toLowerCase();
                pendingName = name;
              },
            )
          : AuthenticatedShell(
              key: ValueKey(user.uid),
              api: widget.api,
              user: user,
              registrationName: snapshot.data?.$2,
            );
    },
  );
}

class AuthenticatedShell extends StatefulWidget {
  const AuthenticatedShell({
    required this.api,
    this.user,
    this.registrationName,
    super.key,
  });
  final RoadMateApi api;

  /// Null in development mode (backend dev auth, no Firebase).
  final User? user;
  final String? registrationName;

  @override
  State<AuthenticatedShell> createState() => _AuthenticatedShellState();
}

class _AuthenticatedShellState extends State<AuthenticatedShell> {
  Object? error;
  StreamSubscription<String>? _tokenSubscription;

  /// The backend rejects every call (409 USER_NOT_SYNCED) until
  /// /auth/sync succeeds, so the shell is shown only after the first sync.
  bool ready = false;

  @override
  void initState() {
    super.initState();
    unawaited(_initialize());
  }

  Future<void> _initialize() async {
    await _syncUser();
    if (mounted && FirebaseBridge.available) {
      _tokenSubscription = FirebaseBridge.tokenRefresh.listen((token) {
        unawaited(_syncUser(fcmToken: token));
      });
    }
  }

  @override
  void dispose() {
    unawaited(_tokenSubscription?.cancel());
    super.dispose();
  }

  Future<void> _syncUser({String? fcmToken}) async {
    try {
      String? token = fcmToken;
      if (token == null) {
        try {
          token = await FirebaseBridge.requestPushToken();
        } on Object catch (pushError) {
          debugPrint(
            'RoadMate could not register push notifications: $pushError',
          );
        }
      }
      if (!mounted) return;
      final user = widget.user;
      final name = (widget.registrationName ?? user?.displayName)?.trim();
      await widget.api.syncUser(
        user == null ? 'RoadMate rider' : name,
        fcmToken: token,
        repairEmailName: user != null && fcmToken == null,
      );
      if (mounted) setState(() => error = null);
    } catch (exception) {
      if (mounted) setState(() => error = exception);
    } finally {
      if (mounted) setState(() => ready = true);
    }
  }

  @override
  Widget build(BuildContext context) {
    if (!ready) {
      return const Scaffold(
        body: Center(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              CircularProgressIndicator(),
              SizedBox(height: 12),
              Text('Đang đồng bộ tài khoản…'),
            ],
          ),
        ),
      );
    }
    return Shell(
      api: widget.api,
      startupError: error,
      onRetryStartup: () {
        setState(() => error = null);
        unawaited(_syncUser());
      },
    );
  }
}

class Shell extends StatefulWidget {
  const Shell({
    required this.api,
    this.startupError,
    this.onRetryStartup,
    super.key,
  });
  final RoadMateApi api;
  final Object? startupError;
  final VoidCallback? onRetryStartup;

  @override
  State<Shell> createState() => _ShellState();
}

class _ShellState extends State<Shell> {
  int index = 0;
  String? activeTripId;
  late final TripRuntime runtime = TripRuntime(widget.api);
  StreamSubscription<SafetyEvent>? _safetyEvents;

  /// One signal per tab: bumped when the tab is opened again, and for all
  /// tabs after a trip starts or finishes, so no tab shows stale data.
  final List<ValueNotifier<int>> _refresh = List.generate(
    6,
    (_) => ValueNotifier(0),
  );
  int _seenDataVersion = 0;

  @override
  void initState() {
    super.initState();
    _safetyEvents = runtime.events.listen(_onSafetyEvent);
    runtime.addListener(_onRuntimeChanged);
    unawaited(_restore());
  }

  void _onRuntimeChanged() {
    if (runtime.dataVersion == _seenDataVersion) return;
    _seenDataVersion = runtime.dataVersion;
    for (final signal in _refresh) {
      signal.value++;
    }
  }

  void _selectTab(int value) {
    if (value == index) {
      _refresh[value].value++;
      return;
    }
    setState(() => index = value);
    _refresh[value].value++;
  }

  Future<void> _restore() async {
    await runtime.restore();
    // An emergency alert survived an app restart: show it again.
    if (mounted && runtime.alerts.active) {
      unawaited(
        roadMateNavigatorKey.currentState?.push(AlertActivePage.route(runtime)),
      );
    }
  }

  void _onSafetyEvent(SafetyEvent event) {
    final navigator = roadMateNavigatorKey.currentState;
    if (navigator == null) return;
    switch (event.type) {
      case SafetyEventType.crash:
        unawaited(navigator.push(CrashAlertPage.route(runtime, event.crash!)));
      case SafetyEventType.idle:
        unawaited(
          navigator.push(
            IdleCheckPage.route(
              runtime,
              event.stoppedFor ??
                  Duration(minutes: runtime.idleDetector.idleMinutes),
            ),
          ),
        );
      case SafetyEventType.restEnded:
        final context = navigator.context;
        ScaffoldMessenger.maybeOf(context)?.showSnackBar(
          const SnackBar(
            content: Text('Hết giờ nghỉ chân – tiếp tục hành trình nhé!'),
          ),
        );
      case SafetyEventType.offRoute:
        final context = navigator.context;
        ScaffoldMessenger.maybeOf(context)?.showSnackBar(
          SnackBar(
            content: Text(
              event.isOffRoute == true
                  ? 'Bạn đang lệch tuyến. Hãy kiểm tra bản đồ.'
                  : 'Đã trở lại tuyến dự kiến.',
            ),
          ),
        );
      case SafetyEventType.lowBattery:
        ScaffoldMessenger.maybeOf(navigator.context)?.showSnackBar(
          const SnackBar(
            content: Text('Pin yếu · Hãy sạc pin để duy trì theo dõi.'),
          ),
        );
    }
  }

  @override
  void dispose() {
    unawaited(_safetyEvents?.cancel());
    runtime.removeListener(_onRuntimeChanged);
    for (final signal in _refresh) {
      signal.dispose();
    }
    runtime.dispose();
    super.dispose();
  }

  void _openNavigation() {
    unawaited(
      Navigator.of(context).push(NavigationPage.route(widget.api, runtime)),
    );
  }

  @override
  Widget build(BuildContext context) => AnimatedBuilder(
    animation: runtime,
    builder: (context, _) => _buildShell(context),
  );

  Widget _buildShell(BuildContext context) {
    final pages = [
      HomePage(
        api: widget.api,
        runtime: runtime,
        onTripCreated: (id) => setState(() => activeTripId = id),
        onOpenTab: _selectTab,
        refresh: _refresh[0],
      ),
      TripsPage(api: widget.api, runtime: runtime, refresh: _refresh[1]),
      JournalPage(
        api: widget.api,
        runtime: runtime,
        tripId: runtime.activeTripId ?? activeTripId,
        refresh: _refresh[2],
      ),
      // Emergency contacts moved to the profile tab (Figma RM/31).
      GroupsPage(api: widget.api, runtime: runtime, refresh: _refresh[3]),
      ProfilePage(api: widget.api, runtime: runtime, refresh: _refresh[4]),
      if (index == 5)
        CommunityPage(
          api: widget.api,
          runtime: runtime,
          key: ValueKey(_refresh[5].value),
        )
      else
        const SizedBox.shrink(),
    ];
    const destinations = [
      NavigationDestination(
        icon: Icon(Icons.home_outlined),
        selectedIcon: Icon(Icons.home),
        label: 'Trang chủ',
      ),
      NavigationDestination(
        icon: Icon(Icons.route_outlined),
        selectedIcon: Icon(Icons.route),
        label: 'Chuyến đi',
      ),
      NavigationDestination(
        icon: Icon(Icons.book_outlined),
        selectedIcon: Icon(Icons.book),
        label: 'Nhật ký',
      ),
      NavigationDestination(
        icon: Icon(Icons.groups_outlined),
        selectedIcon: Icon(Icons.groups),
        label: 'Nhóm',
      ),
      NavigationDestination(
        icon: Icon(Icons.person_outline),
        selectedIcon: Icon(Icons.person),
        label: 'Tôi',
      ),
      NavigationDestination(
        icon: Icon(Icons.explore_outlined),
        selectedIcon: Icon(Icons.explore),
        label: 'Khám phá',
      ),
    ];
    final width = MediaQuery.sizeOf(context).width;
    final rail = width >= 900;
    final compact =
        width < 350 || MediaQuery.textScalerOf(context).scale(11) > 12.5;
    return Scaffold(
      body: Row(
        children: [
          if (rail)
            NavigationRail(
              scrollable: true,
              minWidth: 104,
              groupAlignment: 0,
              labelType: NavigationRailLabelType.all,
              selectedIndex: index,
              onDestinationSelected: _selectTab,
              destinations: [
                for (final d in destinations)
                  NavigationRailDestination(
                    icon: d.icon,
                    selectedIcon: d.selectedIcon,
                    label: Text(d.label),
                  ),
              ],
            ),
          Expanded(
            child: Center(
              child: ConstrainedBox(
                constraints: const BoxConstraints(maxWidth: 800),
                child: SafeArea(
                  child: Column(
                    children: [
                      if (widget.startupError != null)
                        MaterialBanner(
                          content: Text(
                            'Chưa đồng bộ được tài khoản: ${widget.startupError}',
                          ),
                          actions: [
                            TextButton(
                              onPressed: widget.onRetryStartup,
                              child: const Text('Thử lại'),
                            ),
                          ],
                        ),
                      if (runtime.alerts.active)
                        _ActiveBanner(
                          color: RoadMateColors.danger,
                          icon: Icons.emergency,
                          text: 'Cảnh báo khẩn cấp đang hoạt động',
                          onTap: () => unawaited(
                            Navigator.of(context)
                                .push(AlertActivePage.route(runtime)),
                          ),
                        )
                      else if (runtime.isTracking)
                        _ActiveBanner(
                          color: RoadMateColors.primaryDeep,
                          icon: Icons.navigation,
                          text: runtime.resting
                              ? 'Đang nghỉ chân · chạm để mở dẫn đường'
                              : 'Chuyến đi đang chạy · chạm để mở dẫn đường',
                          onTap: _openNavigation,
                        ),
                      Expanded(
                        child: IndexedStack(
                          index: index,
                          children: [
                            for (var i = 0; i < pages.length; i++)
                              KeyedSubtree(
                                key: ValueKey('tab-$i'),
                                child: pages[i],
                              ),
                          ],
                        ),
                      ),
                    ],
                  ),
                ),
              ),
            ),
          ),
        ],
      ),
      bottomNavigationBar: rail
          ? null
          : NavigationBar(
              height: MediaQuery.textScalerOf(context).scale(11) > 12.5
                  ? 90
                  : null,
              selectedIndex: index,
              onDestinationSelected: _selectTab,
              labelBehavior: compact
                  ? NavigationDestinationLabelBehavior.onlyShowSelected
                  : NavigationDestinationLabelBehavior.alwaysShow,
              destinations: destinations,
            ),
    );
  }
}

class _ActiveBanner extends StatelessWidget {
  const _ActiveBanner({
    required this.color,
    required this.icon,
    required this.text,
    required this.onTap,
  });
  final Color color;
  final IconData icon;
  final String text;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => Material(
    color: color,
    child: InkWell(
      onTap: onTap,
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 10),
        child: Row(
          children: [
            Icon(icon, color: Colors.white, size: 20),
            const SizedBox(width: 10),
            Expanded(
              child: Text(
                text,
                style: const TextStyle(
                  color: Colors.white,
                  fontWeight: FontWeight.w700,
                ),
              ),
            ),
            const Icon(Icons.chevron_right, color: Colors.white),
          ],
        ),
      ),
    ),
  );
}
