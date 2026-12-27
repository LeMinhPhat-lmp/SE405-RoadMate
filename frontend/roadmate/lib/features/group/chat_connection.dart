part of '../../main.dart';

/// HTTP handles acknowledged sends and missed messages. SignalR delivers
/// immediate notifications and transient presence/typing updates.
class _ChatConnection {
  _ChatConnection(this.api, this.id, this.onEvent);
  final RoadMateApi api;
  final String id;
  final void Function(String, _Json) onEvent;
  signalr.HubConnection? hub;
  bool stopped = false, joined = false;
  Timer? idle;
  DateTime? last;

  Future<void> start() async {
    try {
      final headers = MessageHeaders();
      final auth = await api._headers();
      if (stopped) return;
      final dev = auth['X-Dev-Uid'];
      if (dev != null) headers.setHeaderValue('X-Dev-Uid', dev);
      final url = Uri.base.resolveUri(api._baseUri).resolve('/hubs/group-chat');
      final connection = signalr.HubConnectionBuilder()
          .withUrl(
            url.toString(),
            options: signalr.HttpConnectionOptions(
              headers: headers,
              requestTimeout: 10000,
              transport: kIsWeb && dev != null
                  ? signalr.HttpTransportType.LongPolling
                  : null,
              accessTokenFactory: dev != null
                  ? null
                  : () async =>
                        (await FirebaseAuth.instance.currentUser
                            ?.getIdToken()) ??
                        '',
            ),
          )
          .withAutomaticReconnect()
          .build();
      hub = connection;
      for (final name in [
        'MessageReceived',
        'MessageDeleted',
        'RemovedFromGroup',
        'GroupPresence',
        'MemberPresenceChanged',
        'MemberTyping',
      ]) {
        connection.on(name, (args) {
          final data = args?.firstOrNull;
          if (!stopped && data is _Json && data['groupId'] == id) {
            onEvent(name, data);
          }
        });
      }
      connection.onreconnecting(({error}) => _reset());
      connection.onclose(({error}) => _reset());
      connection.onreconnected(({connectionId}) => unawaited(_join()));
      await connection.start();
      await _join();
    } catch (_) {
      _reset();
    }
  }

  Future<void> _join() async {
    if (stopped) {
      await hub?.stop();
      return;
    }
    try {
      await hub!.invoke('JoinGroupChannel', args: [id]);
      if (!stopped) {
        joined = true;
        onEvent('sync', {});
      }
    } catch (_) {
      _reset();
    }
  }

  void _reset() {
    joined = false;
    if (!stopped) onEvent('offline', {});
  }

  void typing(String text) {
    if (!joined || stopped) return;
    idle?.cancel();
    if (text.isEmpty) {
      unawaited(_typing(false));
      return;
    }
    final now = DateTime.now();
    if (last == null || now.difference(last!).inMilliseconds > 1300) {
      last = now;
      unawaited(_typing(true));
    }
    idle = Timer(const Duration(seconds: 2), () => unawaited(_typing(false)));
  }

  Future<void> _typing(bool value) async {
    try {
      await hub?.send('SendTyping', args: [id, value]);
    } catch (_) {
      /* transient */
    }
  }

  Future<void> close() async {
    stopped = true;
    idle?.cancel();
    try {
      await hub?.stop();
    } catch (_) {
      /* disconnected */
    }
  }
}
