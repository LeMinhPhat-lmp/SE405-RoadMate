part of '../main.dart';

/// Vietnamese emergency numbers (doc section 10). The app only opens the
/// dialer; it never calls automatically.
const emergencyNumbers = [
  ('115', 'Cấp cứu'),
  ('113', 'Công an'),
  ('112', 'Khẩn cấp'),
  ('114', 'Cứu hoả'),
];

Future<void> openDialer(String number) =>
    launchUrl(Uri(scheme: 'tel', path: number));

String alertTypeLabel(String? type) => switch (type) {
  'crash' => 'Nghi va chạm / té ngã',
  'idle' => 'Dừng quá lâu',
  'sos' => 'SOS',
  'offroute' => 'Lệch tuyến',
  'lowBattery' => 'Pin yếu',
  'lostSignal' => 'Mất sóng',
  'lateReturn' => 'Về trễ',
  _ => 'Cảnh báo',
};

/// Loud siren + strong vibration until stopped.
class SafetyAlarm {
  static bool _playing = false;
  static bool get playing => _playing;

  static Future<void> start() async {
    if (_playing) return;
    _playing = true;
    await NotificationService.startSiren();
    if (!_playing) {
      await NotificationService.stopSiren();
      return;
    }
    try {
      if (await Vibration.hasVibrator()) {
        await Vibration.vibrate(pattern: [0, 800, 400, 800], repeat: 0);
      }
    } on Object catch (error) {
      debugPrint('RoadMate vibration failed: $error');
    }
  }

  static Future<void> pulse() async {
    try {
      if (await Vibration.hasVibrator()) {
        await Vibration.vibrate(pattern: [0, 300, 200, 300]);
      }
    } on Object {
      // Vibration is best effort.
    }
  }

  static Future<void> stop() async {
    _playing = false;
    await NotificationService.stopSiren();
    try {
      await Vibration.cancel();
    } on Object {
      // Ignore: no vibrator.
    }
  }
}

/// Local (on-device) notifications for safety prompts. Works without
/// Firebase so the safety features stay usable offline.
class NotificationService {
  static const channelId = FirebaseBridge.emergencyChannelId;
  static final FlutterLocalNotificationsPlugin _plugin =
      FlutterLocalNotificationsPlugin();
  static bool _ready = false;

  static Future<void> _ensureReady() async {
    if (_ready) return;
    await _plugin.initialize(
      const InitializationSettings(
        android: AndroidInitializationSettings('@mipmap/ic_launcher'),
        iOS: DarwinInitializationSettings(),
      ),
    );
    final android = _plugin
        .resolvePlatformSpecificImplementation<
          AndroidFlutterLocalNotificationsPlugin
        >();
    await android?.createNotificationChannel(
      const AndroidNotificationChannel(
        channelId,
        'RoadMate emergency alerts',
        description: 'High-priority safety alerts for active trips.',
        importance: Importance.max,
        playSound: true,
      ),
    );
    await android?.createNotificationChannel(
      const AndroidNotificationChannel(
        _sirenChannelId,
        'RoadMate siren',
        description: 'Còi báo động khi có sự cố.',
        importance: Importance.max,
        playSound: true,
        sound: _alarmSound,
        audioAttributesUsage: AudioAttributesUsage.alarm,
      ),
    );
    await android?.requestNotificationsPermission();
    _ready = true;
  }

  static const _sirenChannelId = 'roadmate_siren';
  static const _sirenId = 1999;

  /// The device's default alarm tone.
  static const _alarmSound = UriAndroidNotificationSound(
    'content://settings/system/alarm_alert',
  );

  /// Loud siren: a notification on an alarm-usage channel with the
  /// "insistent" flag, so the alarm tone loops until [stopSiren].
  static Future<void> startSiren() async {
    try {
      await _ensureReady();
      await _plugin.show(
        _sirenId,
        'RoadMate: cảnh báo khẩn cấp',
        'Mở app để xác nhận bạn an toàn.',
        NotificationDetails(
          android: AndroidNotificationDetails(
            _sirenChannelId,
            'RoadMate siren',
            channelDescription: 'Còi báo động khi có sự cố.',
            importance: Importance.max,
            priority: Priority.max,
            category: AndroidNotificationCategory.alarm,
            sound: _alarmSound,
            audioAttributesUsage: AudioAttributesUsage.alarm,
            ongoing: true,
            autoCancel: false,
            fullScreenIntent: true,
            // FLAG_INSISTENT: repeat the sound until the notification is cancelled.
            additionalFlags: Int32List.fromList(const [4]),
          ),
          iOS: const DarwinNotificationDetails(
            presentSound: true,
            interruptionLevel: InterruptionLevel.timeSensitive,
          ),
        ),
      );
    } on Object catch (error) {
      debugPrint('RoadMate siren failed: $error');
    }
  }

  static Future<void> cancelCrash() async {
    try {
      await _plugin.cancel(1001);
    } on Object {
      /* Notifications unavailable. */
    }
  }

  static Future<void> stopSiren() async {
    try {
      await _plugin.cancel(_sirenId);
    } on Object {
      // Nothing to stop.
    }
  }

  static Future<void> show(int id, String title, String body) async {
    try {
      await _ensureReady();
      await _plugin.show(
        id,
        title,
        body,
        const NotificationDetails(
          android: AndroidNotificationDetails(
            channelId,
            'RoadMate emergency alerts',
            channelDescription: 'High-priority safety alerts for active trips.',
            importance: Importance.max,
            priority: Priority.high,
            fullScreenIntent: true,
          ),
          iOS: DarwinNotificationDetails(
            interruptionLevel: InterruptionLevel.timeSensitive,
          ),
        ),
      );
    } on Object catch (error) {
      debugPrint('RoadMate local notification failed: $error');
    }
  }
}

/// Snapshot of what the app needs to alert contacts, cached on the device so
/// SOS works without network.
class SafetyProfile {
  const SafetyProfile({this.me = const {}, this.contacts = const []});
  final Map<String, dynamic> me;
  final List<Map<String, dynamic>> contacts;

  static const _key = 'safety_profile';

  Map<String, dynamic> toJson() => {'me': me, 'contacts': contacts};

  factory SafetyProfile.fromJson(Map<String, dynamic> json) => SafetyProfile(
    me: Map<String, dynamic>.from(json['me'] as Map? ?? const {}),
    contacts: (json['contacts'] as List? ?? const [])
        .map((item) => Map<String, dynamic>.from(item as Map))
        .toList(),
  );

  /// Contacts chosen for this trip (all contacts when none were chosen).
  List<Map<String, dynamic>> recipients(List<String> alertContactIds) {
    final chosen = contacts
        .where((contact) => alertContactIds.contains(contact['id']))
        .toList();
    final list = chosen.isEmpty ? [...contacts] : chosen;
    list.sort(
      (a, b) => ((a['priority'] as num?) ?? 9).compareTo(
        (b['priority'] as num?) ?? 9,
      ),
    );
    return list;
  }

  static Future<SafetyProfile> load(RoadMateApi api) async {
    final prefs = await SharedPreferences.getInstance();
    try {
      final profile = SafetyProfile(
        me: await api.getMe(),
        contacts: await api.getContacts(),
      );
      await prefs.setString(_key, jsonEncode(profile.toJson()));
      return profile;
    } on Object {
      final cached = prefs.getString(_key);
      if (cached == null) return const SafetyProfile();
      return SafetyProfile.fromJson(
        Map<String, dynamic>.from(jsonDecode(cached) as Map),
      );
    }
  }
}

/// One emergency alert from raise to resolve (doc 3.4a "Luồng xử lý").
///
/// The backend notifies contacts (SMS + push) and repeats every 2 minutes;
/// the app keeps sending its newest position. A stable clientId means
/// retries after a network failure never notify contacts twice.
class SafetyAlertController extends ChangeNotifier {
  SafetyAlertController({
    required this.api,
    required this.positionProvider,
    required this.batteryProvider,
    this.storageKey = 'active_safety_alert',
    this.onLog,
  });

  final RoadMateApi api;
  final Future<Position?> Function() positionProvider;
  final Future<int?> Function() batteryProvider;
  final void Function(String message)? onLog;

  static const repeatInterval = Duration(minutes: 2);
  static const _retryInterval = Duration(seconds: 20);
  final String storageKey;

  String? tripId;
  String? type;
  String? clientId;
  Map<String, dynamic>? alert;
  DateTime? raisedAt;
  DateTime? nextUpdateAt;
  DateTime? locationAt;
  double? locationAccuracy;
  bool groupNotified = false;
  bool _notifyingGroup = false;
  double? lat;
  double? lng;
  int? battery;
  String? error;
  bool sending = false;
  bool _resolvePending = false;
  bool _falseAlarm = false;
  bool _resolutionRequestedDuringSend = false;
  Timer? _timer;
  bool _disposed = false;

  bool get active => type != null;
  bool get resolutionPending => _resolvePending;

  /// Raised locally but not yet accepted by the server (offline).
  bool get queued => active && alert == null;

  String? get alertId => alert?['id'] as String?;

  Future<void> restore() async {
    final prefs = await SharedPreferences.getInstance();
    final saved = prefs.getString(storageKey);
    if (_disposed || saved == null) return;
    final json = Map<String, dynamic>.from(jsonDecode(saved) as Map);
    tripId = json['tripId'] as String?;
    type = json['type'] as String?;
    clientId = json['clientId'] as String?;
    groupNotified = json['groupNotified'] == true;
    locationAt = parseTime(json['locationAt']);
    locationAccuracy = asDouble(json['locationAccuracy']);
    lat = asDouble(json['lat']);
    lng = asDouble(json['lng']);
    raisedAt = parseTime(json['raisedAt']);
    final alertJson = json['alert'];
    alert = alertJson == null
        ? null
        : Map<String, dynamic>.from(alertJson as Map);
    _resolvePending = json['resolvePending'] == true;
    _falseAlarm = json['falseAlarm'] == true;
    notifyListeners();
    _schedule(
      _resolvePending || alert == null ? Duration.zero : repeatInterval,
    );
  }

  Future<void> _persist() async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString(
      storageKey,
      jsonEncode({
        'tripId': tripId,
        'type': type,
        'clientId': clientId,
        'groupNotified': groupNotified,
        'locationAt': locationAt?.toUtc().toIso8601String(),
        'locationAccuracy': locationAccuracy,
        'lat': lat,
        'lng': lng,
        'raisedAt': raisedAt?.toUtc().toIso8601String(),
        'alert': alert,
        'resolvePending': _resolvePending,
        'falseAlarm': _falseAlarm,
      }),
    );
  }

  /// Starts an alert of [alertType] for [forTripId]. Does nothing when an
  /// alert is already running.
  Future<void> raise(
    String forTripId,
    String alertType, {
    Position? fallback,
  }) async {
    if (_disposed || active) return;
    tripId = forTripId;
    type = alertType;
    clientId = '$alertType-${DateTime.now().microsecondsSinceEpoch}';
    final requestClientId = clientId;
    raisedAt = DateTime.now();
    alert = null;
    error = null;
    onLog?.call('raise $alertType alert');
    groupNotified = false;
    lat = fallback?.latitude;
    lng = fallback?.longitude;
    locationAt = fallback?.timestamp;
    locationAccuracy = fallback?.accuracy;
    battery = null;
    notifyListeners();
    try {
      await _persist();
    } on Object catch (e) {
      onLog?.call('alert storage failed, attempting immediate delivery: $e');
    }
    if (!active || tripId != forTripId || clientId != requestClientId) return;
    await _send();
  }

  // Best effort, independent of the contact queue. Both the original opt-in
  // and current group attachment must match. A stable key deduplicates retries.
  Future<void> _notifyGroup(String trip, String key) async {
    if (_notifyingGroup || groupNotified) return;
    _notifyingGroup = true;
    bool current() => !_disposed && clientId == key && !_resolvePending;
    try {
      final prefs = await SharedPreferences.getInstance();
      final group = prefs.getString('crash_group_$trip');
      if (group == null || !current()) return;
      final latest = await api.getTrip(trip);
      if (!current() ||
          latest['groupId'] != group ||
          latest['status'] != 'active' ||
          prefs.getString('crash_group_$trip') != group) {
        return;
      }
      await api.sendGroupMessage(
        group,
        type: 'text',
        clientId: key,
        text: 'RoadMate nghi có va chạm. Tôi cần hỗ trợ. Hãy kiểm tra vị trí của tôi trên bản đồ nhóm.',
      );
      if (!current()) return;
      groupNotified = true;
      await _persist();
      if (current()) notifyListeners();
    } on Object catch (e) {
      onLog?.call('group notification pending: $e');
    } finally {
      _notifyingGroup = false;
    }
  }

  Future<void> _refreshLocation() async {
    final key = clientId;
    try {
      final position = await positionProvider();
      if (position != null &&
          key == clientId &&
          (type != 'crash' ||
              (usableCrashLocation(position, DateTime.now()) &&
                  (locationAt == null ||
                      !position.timestamp.isBefore(locationAt!))))) {
        locationAt = position.timestamp;
        locationAccuracy = position.accuracy;
        lat = position.latitude;
        lng = position.longitude;
      }
    } on Object {
      // Keep the last known position.
    }
    try {
      battery = await batteryProvider();
    } on Object {
      // Battery is optional.
    }
  }

  Future<void> _send() async {
    final id = tripId;
    if (_disposed || id == null || !active || sending) return;
    final requestClientId = clientId;
    sending = true;
    notifyListeners();
    try {
      if (_resolvePending) {
        final resolvingAlertId = alertId;
        if (resolvingAlertId == null) {
          if (tripId == id && clientId == requestClientId) {
            await _clear();
          }
          return;
        }
        if (_falseAlarm) {
          await api.cancelAlert(resolvingAlertId);
        } else {
          await api.resolveAlert(resolvingAlertId);
        }
        if (!active ||
            tripId != id ||
            clientId != requestClientId ||
            alertId != resolvingAlertId) {
          return;
        }
        onLog?.call('alert resolved on server');
        await _clear();
        return;
      }
      if (type == 'crash' && requestClientId != null) {
        unawaited(_notifyGroup(id, requestClientId));
      }
      await _refreshLocation();
      if (_disposed || !active || tripId != id || clientId != requestClientId) {
        return;
      }
      final latitude = lat;
      final longitude = lng;
      if (latitude == null || longitude == null) {
        throw StateError('Chưa có vị trí GPS. Đang thử lại.');
      }
      if (alert == null) {
        final createdAlert = await api.createAlert(
          id,
          clientId: clientId!,
          type: type!,
          lat: latitude,
          lng: longitude,
          battery: battery,
        );
        if (!active || tripId != id || clientId != requestClientId) return;
        alert = createdAlert;
        onLog?.call('alert ${alert!['id']} accepted by server');
      } else {
        final currentAlertId = alertId;
        if (currentAlertId == null) return;
        await api.updateAlertLocation(
          currentAlertId,
          lat: latitude,
          lng: longitude,
          battery: battery,
        );
        if (!active ||
            tripId != id ||
            clientId != requestClientId ||
            alertId != currentAlertId) {
          return;
        }
        await _refreshDeliveries(id);
        onLog?.call('alert location updated');
      }
      if (!active || tripId != id || clientId != requestClientId) return;
      error = null;
      await _persist();
      _schedule(repeatInterval);
    } on Object catch (exception) {
      error = exception.toString();
      onLog?.call(
        _resolvePending
            ? 'resolve failed, retrying: $exception'
            : 'alert send failed, retrying: $exception',
      );
      _schedule(
        _resolvePending
            ? _retryInterval
            : alert == null
            ? _retryInterval
            : repeatInterval,
      );
    } finally {
      sending = false;
      if (!_disposed) notifyListeners();
      if (_resolutionRequestedDuringSend) {
        _resolutionRequestedDuringSend = false;
        _schedule(Duration.zero);
      } else if (active && clientId != requestClientId) {
        _schedule(Duration.zero);
      }
    }
  }

  Future<void> refreshStatus() async {
    final id = tripId;
    if (_disposed || id == null || alertId == null || sending || !active) {
      return;
    }
    await _refreshDeliveries(id);
    if (!_disposed && id == tripId) notifyListeners();
  }

  Future<void> _refreshDeliveries(String forTripId) async {
    try {
      final id = alertId;
      final alerts = await api.getAlerts(forTripId);
      if (_disposed || forTripId != tripId || id != alertId) return;
      final current = alerts.where((item) => item['id'] == alertId);
      if (current.isNotEmpty) alert = current.first;
    } on Object {
      // Delivery status is informational only.
    }
  }

  void _schedule(Duration delay) {
    _timer?.cancel();
    if (_disposed || !active) return;
    nextUpdateAt = DateTime.now().add(delay);
    _timer = Timer(delay, () => unawaited(_send()));
  }

  /// SMS composer prefilled for [recipients]: the manual fallback when the
  /// server cannot be reached (iOS and Android both need the user to tap
  /// send).
  Uri smsFallbackUri(
    SafetyProfile profile,
    List<Map<String, dynamic>> recipients,
  ) {
    final phones = recipients.map((contact) => contact['phone']).join(',');
    final me = profile.me;
    final parts = <String>[
      '[RoadMate] ${me['name'] ?? 'Mình'} cần giúp: ${alertTypeLabel(type)}.',
      if (lat != null && lng != null) 'Vị trí: ${googleMapsLink(lat!, lng!)}',
      if (type == 'crash' && locationAt != null)
        'GPS ${formatClock(locationAt!.toLocal())} (±${locationAccuracy?.round()} m).',
      if (raisedAt != null) 'Lúc ${formatClock(raisedAt!)}.',
      if (me['bloodType'] != null) 'Nhóm máu ${me['bloodType']}.',
      if (me['plateNumber'] != null) 'Biển số ${me['plateNumber']}.',
      if (battery != null) 'Pin $battery%.',
    ];
    return Uri.parse(
      'sms:$phones?body=${Uri.encodeComponent(parts.join(' '))}',
    );
  }

  /// The rider is safe: closes the alert on the server and stops repeating.
  Future<void> resolve({bool falseAlarm = false}) async {
    if (_resolvePending) {
      if (!sending) await _send();
      return;
    }
    _falseAlarm = falseAlarm;
    final id = alertId;
    _timer?.cancel();
    if (type != 'offroute' && type != 'lowBattery' && SafetyAlarm.playing) {
      await SafetyAlarm.stop();
    }
    if (id == null && !sending) {
      await _clear();
      return;
    }
    _resolvePending = true;
    await _persist();
    onLog?.call('alert resolution requested');
    if (sending) {
      _resolutionRequestedDuringSend = true;
      return;
    }
    await _send();
  }

  /// Clears local alert state after the server finishes its trip and closes
  /// that trip's open alerts.
  Future<void> clearAfterTripFinished(String finishedTripId) async {
    if (tripId != finishedTripId) return;
    _timer?.cancel();
    if (type != 'offroute' && type != 'lowBattery' && SafetyAlarm.playing) {
      await SafetyAlarm.stop();
    }
    await _clear();
  }

  Future<void> _clear() async {
    _timer?.cancel();
    tripId = null;
    type = null;
    clientId = null;
    alert = null;
    raisedAt = null;
    nextUpdateAt = null;
    error = null;
    _resolvePending = false;
    _falseAlarm = false;
    _resolutionRequestedDuringSend = false;
    try {
      final prefs = await SharedPreferences.getInstance();
      await prefs.remove(storageKey);
    } finally {
      if (!_disposed) notifyListeners();
    }
  }

  @override
  void dispose() {
    _disposed = true;
    _timer?.cancel();
    super.dispose();
  }
}

bool usableCrashLocation(Position fix, DateTime now) {
  final age = now.difference(fix.timestamp);
  return !fix.isMocked &&
      !age.isNegative &&
      age <= const Duration(seconds: 60) &&
      fix.accuracy.isFinite &&
      fix.accuracy >= 0 &&
      fix.accuracy <= 40 &&
      fix.latitude.abs() <= 90 &&
      fix.longitude.abs() <= 180;
}
