part of '../main.dart';

const apiBaseUrl = String.fromEnvironment(
  'ROAD_MATE_API_URL',
  defaultValue: 'https://se405--roadmate-api--ljblxjftqwc2.code.run/api/v1',
);

class RoadMateApiException implements Exception {
  const RoadMateApiException({
    required this.statusCode,
    required this.message,
    required this.uri,
    this.code,
    this.traceId,
  });

  final int? statusCode;
  final String message;
  final Uri uri;
  final String? code;
  final String? traceId;

  /// True when the request never reached the server (timeout, offline).
  bool get isNetworkError => statusCode == null;

  @override
  String toString() =>
      'RoadMate API${statusCode == null ? '' : ' $statusCode'}: $message';
}

class RoadMateApi {
  RoadMateApi(this._client, {String baseUrl = apiBaseUrl, this.trackingOrigin})
    : _baseUri = Uri.parse(baseUrl);

  final http.Client _client;
  final Uri _baseUri;
  final String? trackingOrigin;
  SharedPreferences? _prefs;
  // Notify other mounted feed, bookmark and detail views of a social mutation.
  final _socialChange = ValueNotifier<_Json?>(null);

  Uri _uri(String path) {
    final relative = Uri.parse(path);
    final basePath = _baseUri.path.endsWith('/')
        ? _baseUri.path
        : '${_baseUri.path}/';
    final relativePath = relative.path.startsWith('/')
        ? relative.path.substring(1)
        : relative.path;
    return _baseUri.replace(
      path: '$basePath$relativePath',
      query: relative.hasQuery ? relative.query : null,
    );
  }

  Future<Map<String, String>> _headers({bool includeCredentials = true}) async {
    final headers = {
      'Content-Type': 'application/json',
      'Accept': 'application/json',
    };
    if (!includeCredentials) return headers;
    _prefs ??= await SharedPreferences.getInstance();
    if (FirebaseBridge.available) {
      final token = await FirebaseAuth.instance.currentUser?.getIdToken();
      if (token != null) headers['Authorization'] = 'Bearer $token';
    } else {
      headers['X-Dev-Uid'] = _prefs?.getString('devUid') ?? 'user1';
    }
    return headers;
  }

  Future<dynamic> _request(
    String method,
    String path, {
    Object? body,
    bool anonymous = false,
    Future<void>? abortTrigger,
    Duration timeout = const Duration(seconds: 10),
  }) async {
    final uri = _uri(path);
    final request = abortTrigger == null
        ? http.Request(method, uri)
        : http.AbortableRequest(method, uri, abortTrigger: abortTrigger);
    request.headers.addAll(await _headers(includeCredentials: !anonymous));
    if (body != null) request.body = jsonEncode(body);
    final http.StreamedResponse response;
    try {
      response = await _client
          .send(request)
          .timeout(
            timeout,
            onTimeout: () => throw RoadMateApiException(
              statusCode: null,
              message: 'Request timed out',
              uri: uri,
            ),
          );
    } on RoadMateApiException {
      rethrow;
    } on Object catch (exception) {
      throw RoadMateApiException(
        statusCode: null,
        message: 'Không kết nối được máy chủ ($exception)',
        uri: uri,
      );
    }
    final text = await response.stream.bytesToString();
    if (response.statusCode < 200 || response.statusCode >= 300) {
      throw _problemException(uri, response.statusCode, text);
    }
    if (text.isEmpty) return null;
    try {
      return jsonDecode(text);
    } on FormatException {
      throw RoadMateApiException(
        statusCode: response.statusCode,
        message: 'The server returned invalid JSON',
        uri: uri,
      );
    }
  }

  static RoadMateApiException _problemException(
    Uri uri,
    int status,
    String text,
  ) {
    String? code;
    String? traceId;
    var message = text.isEmpty ? 'Request failed' : text;
    try {
      final body = jsonDecode(text);
      if (body is Map) {
        final detail = body['detail'] ?? body['title'];
        if (detail != null) message = detail.toString();
        if (body['code'] case final String value) code = value;
        if (body['traceId'] case final String id) traceId = id;
      }
    } on FormatException {
      // Plain-text error body.
    }
    return RoadMateApiException(
      uri: uri,
      statusCode: status,
      message: message,
      code: code,
      traceId: traceId,
    );
  }

  Map<String, dynamic> _map(Object? value) =>
      Map<String, dynamic>.from(value as Map);

  List<Map<String, dynamic>> _list(Object? value) => (value as List? ?? [])
      .map((item) => Map<String, dynamic>.from(item as Map))
      .toList();

  void dispose() => _client.close();

  // ---------- RoadMate AI

  Future<ChatReply> askAssistant(
    String content, {
    String? sessionId,
    String? tripId,
  }) async {
    final reply = _map(
      await _request(
        'POST',
        '/chatbot/ask',
        // The LLM provider has a 30-second default timeout on the server.
        timeout: const Duration(seconds: 45),
        body: {
          'content': content.trim(),
          'sessionId': ?sessionId,
          if (sessionId == null) 'tripId': ?tripId,
        },
      ),
    );
    return (
      session: ChatSession.fromJson(_map(reply['session'])),
      user: ChatMessage.fromJson(_map(reply['userMessage'])),
      assistant: ChatMessage.fromJson(_map(reply['assistantMessage'])),
    );
  }

  Future<ChatPage<ChatSession>> chatSessions({String? cursor}) =>
      _chatPage('/chatbot/sessions', cursor, ChatSession.fromJson);

  Future<ChatPage<ChatMessage>> chatMessages(
    String sessionId, {
    String? cursor,
  }) => _chatPage(
    '/chatbot/sessions/$sessionId/messages',
    cursor,
    ChatMessage.fromJson,
  );

  Future<ChatPage<T>> _chatPage<T>(
    String path,
    String? cursor,
    T Function(Map<String, dynamic>) decode,
  ) async {
    final query = Uri(queryParameters: {'limit': '50', 'cursor': ?cursor})
        .query;
    final page = _map(await _request('GET', '$path?$query'));
    return (
      items: _list(page['items']).map(decode).toList(),
      nextCursor: page['nextCursor'] as String?,
    );
  }

  Future<void> deleteChatSession(String id) async {
    await _request('DELETE', '/chatbot/sessions/$id');
  }

  // ---------- Account

  Future<void> syncUser(
    String? displayName, {
    String? fcmToken,
    bool repairEmailName = false,
  }) async {
    final name = displayName?.trim();
    final result = await _request(
      'POST',
      '/auth/sync',
      body: {
        'name': name == null || name.isEmpty ? null : name,
        'fcmToken': fcmToken,
      },
    );
    // The server preserves existing profile names. Only repair the old
    // email fallback when we have an actual display name for this user.
    if (!repairEmailName ||
        result is! Map ||
        name == null ||
        name.isEmpty ||
        name.length > 200) {
      return;
    }
    final email = (result['email'] as String?)?.trim().toLowerCase();
    final stored = (result['name'] as String?)?.trim().toLowerCase();
    if (email != null &&
        email.isNotEmpty &&
        stored == email &&
        name.toLowerCase() != email) {
      await updateMe(name: name);
    }
  }

  Future<Map<String, dynamic>> getMe() async =>
      _map(await _request('GET', '/me'));

  /// One authenticated operation. Never wait on a client-side storage upload.
  Future<String?> saveAvatar(Uint8List? png) async {
    final path = png == null ? '/me' : '/me/avatar';
    const deadline = Duration(seconds: 25);
    final abort = Completer<void>();
    final result =
        await _request(
          'PUT',
          path,
          body: png == null ? {'avatarUrl': ''} : {'png': base64Encode(png)},
          abortTrigger: abort.future,
          timeout: deadline,
        ).timeout(
          deadline,
          onTimeout: () {
            abort.complete();
            throw RoadMateApiException(
              statusCode: null,
              message: 'Request timed out',
              uri: _uri(path),
            );
          },
        );
    if (png == null) return null;
    final url = _map(result)['avatarUrl'];
    if (url is! String || Uri.tryParse(url)?.scheme != 'https') {
      throw 'Máy chủ không trả về địa chỉ ảnh hợp lệ.';
    }
    return url;
  }

  /// Only non-null fields are changed by the backend.
  Future<Map<String, dynamic>> updateMe({
    String? name,
    String? bloodType,
    String? medicalNotes,
    String? vehicleType,
    String? plateNumber,
    int? idleMinutes,
    String? crashSensitivity,
    String? theme,
    String? language,
  }) async => _map(
    await _request(
      'PUT',
      '/me',
      body: {
        'name': name,
        'bloodType': bloodType,
        'medicalNotes': medicalNotes,
        'vehicleType': vehicleType,
        'plateNumber': plateNumber,
        'idleMinutes': idleMinutes,
        'crashSensitivity': crashSensitivity,
        'theme': theme,
        'language': ?language,
      },
    ),
  );

  // ---------- Emergency contacts

  Future<List<Map<String, dynamic>>> getContacts() async =>
      _list(await _request('GET', '/emergency-contacts'));

  Future<void> addContact(
    String name,
    String phone,
    String relation, {
    int priority = 1,
  }) => _request(
    'POST',
    '/emergency-contacts',
    body: {
      'name': name,
      'phone': phone,
      'relation': relation,
      'priority': priority,
    },
  );

  Future<void> updateContact(
    String id, {
    required String name,
    required String phone,
    required String relation,
    required int priority,
  }) => _request(
    'PUT',
    '/emergency-contacts/$id',
    body: {
      'name': name,
      'phone': phone,
      'relation': relation,
      'priority': priority,
    },
  );

  Future<void> deleteContact(String id) =>
      _request('DELETE', '/emergency-contacts/$id');

  Future<dynamic> testContact(String id) =>
      _request('POST', '/emergency-contacts/$id/test');

  // ---------- Trips

  Future<List<Map<String, dynamic>>> getTrips({String? status}) async => _list(
    await _request('GET', status == null ? '/trips' : '/trips?status=$status'),
  );

  Future<Map<String, dynamic>> getTrip(String id) async =>
      _map(await _request('GET', '/trips/$id'));

  Map<String, dynamic> _tripBody({
    required String title,
    required Map<String, dynamic> origin,
    required Map<String, dynamic> destination,
    required List<Map<String, dynamic>> waypoints,
    String? plannedPolyline,
    double? distanceKm,
    int? etaMinutes,
    required bool avoidHighway,
    required bool avoidToll,
    DateTime? expectedReturnTime,
    int? idleMinutes,
    String? crashSensitivity,
    required bool liveShare,
    required List<String> alertContactIds,
  }) => {
    'title': title,
    'origin': origin,
    'destination': destination,
    'waypoints': waypoints,
    'plannedPolyline': plannedPolyline,
    'distanceKm': distanceKm,
    'etaMinutes': etaMinutes,
    'avoidHighway': avoidHighway,
    'avoidToll': avoidToll,
    'expectedReturnTime': expectedReturnTime?.toUtc().toIso8601String(),
    'idleMinutes': idleMinutes,
    'crashSensitivity': crashSensitivity,
    'liveShare': liveShare,
    'alertContactIds': alertContactIds,
  };

  /// [origin]/[destination] are `{name, lat, lng}`; [waypoints] are
  /// `{name, lat, lng, plannedStayMin}` in visiting order.
  Future<Map<String, dynamic>> createTrip({
    required String title,
    required Map<String, dynamic> origin,
    required Map<String, dynamic> destination,
    List<Map<String, dynamic>> waypoints = const [],
    String? plannedPolyline,
    double? distanceKm,
    int? etaMinutes,
    bool avoidHighway = false,
    bool avoidToll = false,
    DateTime? expectedReturnTime,
    int? idleMinutes,
    String? crashSensitivity,
    bool liveShare = true,
    List<String> alertContactIds = const [],
  }) async => _map(
    await _request(
      'POST',
      '/trips',
      body: _tripBody(
        title: title,
        origin: origin,
        destination: destination,
        waypoints: waypoints,
        plannedPolyline: plannedPolyline,
        distanceKm: distanceKm,
        etaMinutes: etaMinutes,
        avoidHighway: avoidHighway,
        avoidToll: avoidToll,
        expectedReturnTime: expectedReturnTime,
        idleMinutes: idleMinutes,
        crashSensitivity: crashSensitivity,
        liveShare: liveShare,
        alertContactIds: alertContactIds,
      ),
    ),
  );

  Future<Map<String, dynamic>> updateTrip(
    String id, {
    required String title,
    required Map<String, dynamic> origin,
    required Map<String, dynamic> destination,
    List<Map<String, dynamic>> waypoints = const [],
    String? plannedPolyline,
    double? distanceKm,
    int? etaMinutes,
    bool avoidHighway = false,
    bool avoidToll = false,
    DateTime? expectedReturnTime,
    int? idleMinutes,
    String? crashSensitivity,
    bool liveShare = true,
    List<String> alertContactIds = const [],
  }) async => _map(
    await _request(
      'PUT',
      '/trips/$id',
      body: _tripBody(
        title: title,
        origin: origin,
        destination: destination,
        waypoints: waypoints,
        plannedPolyline: plannedPolyline,
        distanceKm: distanceKm,
        etaMinutes: etaMinutes,
        avoidHighway: avoidHighway,
        avoidToll: avoidToll,
        expectedReturnTime: expectedReturnTime,
        idleMinutes: idleMinutes,
        crashSensitivity: crashSensitivity,
        liveShare: liveShare,
        alertContactIds: alertContactIds,
      ),
    ),
  );

  Future<void> deleteTrip(String id) => _request('DELETE', '/trips/$id');

  /// Returns `{trip, trackingUrl, warnings}`. Null fields keep the values
  /// saved on the draft.
  Future<Map<String, dynamic>> startTrip(
    String id, {
    DateTime? expectedReturnTime,
    List<String>? alertContactIds,
    bool? liveShare,
  }) async => _map(
    await _request(
      'POST',
      '/trips/$id/start',
      body: {
        'expectedReturnTime': expectedReturnTime?.toUtc().toIso8601String(),
        'alertContactIds': alertContactIds,
        'liveShare': liveShare,
      },
    ),
  );

  Future<void> finishTrip(String id) async {
    await _request('POST', '/trips/$id/finish');
  }

  /// Returns `{trip, stats}`.
  Future<Map<String, dynamic>> getTripSummary(String id) async =>
      _map(await _request('GET', '/trips/$id/summary'));

  /// Returns weather for the origin, waypoints and destination of a trip.
  Future<Map<String, dynamic>> getTripWeather(String id) async =>
      _map(await _request('GET', '/trips/$id/weather'));

  Future<void> setRest(String tripId, int minutes) =>
      _request('POST', '/trips/$tripId/rest', body: {'minutes': minutes});

  Future<void> clearRest(String tripId) =>
      _request('DELETE', '/trips/$tripId/rest');

  // ---------- Alerts

  /// [clientId] must stay the same across retries so the backend does not
  /// notify contacts twice.
  Future<Map<String, dynamic>> createAlert(
    String tripId, {
    required String clientId,
    required String type,
    required double lat,
    required double lng,
    int? battery,
  }) async => _map(
    await _request(
      'POST',
      '/trips/$tripId/alerts',
      body: {
        'clientId': clientId,
        'type': type,
        'lat': lat,
        'lng': lng,
        'battery': battery,
      },
    ),
  );

  Future<Map<String, dynamic>> previewAck(String token) async => _map(
    await _request(
      'GET',
      '/public/ack/${Uri.encodeComponent(token)}',
      anonymous: true,
    ),
  );

  Future<void> confirmAck(String token) async {
    final response = _map(
      await _request(
        'POST',
        '/public/ack/${Uri.encodeComponent(token)}',
        anonymous: true,
      ),
    );
    if (response['ackedAt'] == null) {
      throw const FormatException('Missing acknowledgement');
    }
  }

  Future<List<Map<String, dynamic>>> getAlerts(String tripId) async =>
      _list(await _request('GET', '/trips/$tripId/alerts'));

  Future<void> updateAlertLocation(
    String alertId, {
    required double lat,
    required double lng,
    int? battery,
  }) => _request(
    'POST',
    '/alerts/$alertId/locations',
    body: {'lat': lat, 'lng': lng, 'battery': battery},
  );

  /// "Tôi ổn" – false alarm.
  Future<void> cancelAlert(String alertId) =>
      _request('POST', '/alerts/$alertId/cancel');

  /// "Tôi đã an toàn" after contacts were notified.
  Future<void> resolveAlert(String alertId) =>
      _request('POST', '/alerts/$alertId/resolve');

  /// Backend demo simulator (Debug:EnableSimulator). Dry-run by default.
  Future<Map<String, dynamic>> simulateAlert(
    String tripId, {
    required String type,
    double? lat,
    double? lng,
  }) async => _map(
    await _request(
      'POST',
      '/debug/simulate-alert',
      body: {
        'tripId': tripId,
        'type': type,
        'lat': lat,
        'lng': lng,
        'dryRun': true,
      },
    ),
  );

  // ---------- Journal

  Future<Map<String, dynamic>> getJournal(String tripId) async {
    final offsetHours = DateTime.now().timeZoneOffset.inHours;
    return _map(
      await _request('GET', '/trips/$tripId/journal?tzOffset=$offsetHours'),
    );
  }

  Future<List<Map<String, dynamic>>> getMemories(String tripId) async =>
      _list(await _request('GET', '/trips/$tripId/memories'));

  Future<void> addMemory(
    String tripId,
    String text, {
    double? lat,
    double? lng,
    String? mood,
    String? placeName,
    int? rating,
  }) => _request(
    'POST',
    '/trips/$tripId/memories',
    body: {
      'type': 'note',
      'mediaPath': null,
      'text': text,
      'lat': lat,
      'lng': lng,
      'mood': mood,
      'placeName': placeName,
      'rating': rating,
      'takenAt': DateTime.now().toUtc().toIso8601String(),
    },
  );

  /// Uploads a photo through the backend signed URL, then saves the memory.
  Future<void> addPhotoMemory(
    String tripId, {
    required List<int> bytes,
    required String contentType,
    String? text,
    double? lat,
    double? lng,
  }) async {
    final upload = _map(
      await _request(
        'POST',
        '/trips/$tripId/media/upload-url',
        body: {
          'kind': 'photo',
          'contentType': contentType,
          'sizeBytes': bytes.length,
        },
      ),
    );
    final uploadUri = Uri.parse(upload['uploadUrl'] as String);
    final put = http.Request(upload['method'] as String? ?? 'PUT', uploadUri)
      ..bodyBytes = bytes
      ..headers.addAll(
        Map<String, String>.from(upload['headers'] as Map? ?? const {}),
      );
    final response = await _client
        .send(put)
        .timeout(const Duration(seconds: 60));
    await response.stream.drain<void>();
    if (response.statusCode < 200 || response.statusCode >= 300) {
      throw RoadMateApiException(
        statusCode: response.statusCode,
        message: 'Tải ảnh lên thất bại',
        uri: uploadUri,
      );
    }
    await _request(
      'POST',
      '/trips/$tripId/memories',
      body: {
        'type': 'photo',
        'mediaPath': upload['mediaPath'],
        'text': text,
        'lat': lat,
        'lng': lng,
        'mood': null,
        'placeName': null,
        'rating': null,
        'takenAt': DateTime.now().toUtc().toIso8601String(),
      },
    );
  }

  Future<void> deleteMemory(String memoryId) =>
      _request('DELETE', '/memories/$memoryId');

  // ---------- Maps

  Future<Map<String, dynamic>> getDirections({
    required double originLat,
    required double originLng,
    required double destinationLat,
    required double destinationLng,
    List<Map<String, double>> waypoints = const [],
    bool avoidHighway = false,
    bool avoidToll = false,
  }) async => _map(
    await _request(
      'POST',
      '/routes/directions',
      body: {
        'origin': {'lat': originLat, 'lng': originLng},
        'destination': {'lat': destinationLat, 'lng': destinationLng},
        'waypoints': waypoints,
        'avoidHighway': avoidHighway,
        'avoidToll': avoidToll,
        'vehicle': 'motorbike',
      },
    ),
  );

  Future<List<Map<String, dynamic>>> autocomplete(
    String query, {
    double? lat,
    double? lng,
  }) async {
    final near = lat == null || lng == null
        ? ''
        : '&lat=$lat&lng=$lng&withDistance=true';
    return _list(
      await _request(
        'GET',
        '/places/autocomplete?q=${Uri.encodeQueryComponent(query)}$near',
      ),
    );
  }

  Future<Map<String, dynamic>> getPlace(String placeId) async =>
      _map(await _request('GET', '/places/${Uri.encodeComponent(placeId)}'));

  Future<Map<String, dynamic>> reverseGeocode(double lat, double lng) async =>
      _map(await _request('GET', '/places/reverse?lat=$lat&lng=$lng'));

  // ---------- Groups (doc 3.7)

  Future<List<Map<String, dynamic>>> getGroups() async =>
      _list(await _request('GET', '/groups'));

  /// Full room: code, members with last positions, meeting point.
  Future<Map<String, dynamic>> getGroup(String id) async =>
      _map(await _request('GET', '/groups/$id'));

  Future<Map<String, dynamic>> createGroup({
    required String name,
    String? meetingName,
    double? meetingLat,
    double? meetingLng,
    DateTime? departAt,
  }) async => _map(
    await _request(
      'POST',
      '/groups',
      body: {
        'name': name,
        'meetingName': meetingName,
        'meetingLat': meetingLat,
        'meetingLng': meetingLng,
        'departAt': departAt?.toUtc().toIso8601String(),
      },
    ),
  );

  /// Leader-only route update. Other room settings are preserved.
  Future<Map<String, dynamic>> setGroupRoute(
    String id,
    Map<String, dynamic> destination, {
    Map<String, dynamic>? origin,
    String? description,
  }) async => _map(
    await _request(
      'PATCH',
      '/groups/$id/settings',
      body: {
        if (origin != null) ...{
          'originName': origin['name'],
          'originLat': origin['lat'],
          'originLng': origin['lng'],
        },
        'destName': destination['name'],
        'destLat': destination['lat'],
        'destLng': destination['lng'],
        'description': ?description,
      },
    ),
  );

  Future<Map<String, dynamic>> joinGroup(String code) async =>
      _map(await _request('POST', '/groups/join', body: {'code': code}));

  Future<void> leaveGroup(String id) => _request('POST', '/groups/$id/leave');

  Future<void> removeGroupMember(String id, String memberUserId) =>
      _request('DELETE', '/groups/$id/members/$memberUserId');

  Future<dynamic> setMeetingPoint(
    String id, {
    String? name,
    required double lat,
    required double lng,
    DateTime? departAt,
  }) => _request(
    'PUT',
    '/groups/$id/meeting-point',
    body: {
      'name': name,
      'lat': lat,
      'lng': lng,
      'departAt': departAt?.toUtc().toIso8601String(),
    },
  );

  /// Leader starts riding: straggler alerts turn on.
  Future<dynamic> startGroup(String id) =>
      _request('POST', '/groups/$id/start');

  Future<dynamic> closeGroup(String id) =>
      _request('POST', '/groups/$id/close');

  Future<dynamic> regenerateGroupCode(String id) =>
      _request('POST', '/groups/$id/code');

  Future<Map<String, dynamic>> groupMessagePage(
    String id, {
    String? cursor,
  }) async {
    final query = Uri(queryParameters: {'limit': '50', 'cursor': ?cursor})
        .query;
    return _map(await _request('GET', '/groups/$id/messages/paged?$query'));
  }

  /// Messages newer than [since] (all recent ones when null).
  Future<List<Map<String, dynamic>>> getGroupMessages(
    String id, {
    DateTime? since,
  }) async => _list(
    await _request(
      'GET',
      since == null
          ? '/groups/$id/messages'
          : '/groups/$id/messages?since=${Uri.encodeQueryComponent(since.toUtc().toIso8601String())}',
    ),
  );

  /// [type] is quick | text | location. The same [clientId] on a retry
  /// never posts the message twice.
  Future<Map<String, dynamic>> sendGroupMessage(
    String id, {
    required String type,
    required String clientId,
    String? mediaPath,
    String? replyToMessageId,
    String? quickType,
    String? text,
    double? lat,
    double? lng,
    String? placeName,
  }) async => _map(
    await _request(
      'POST',
      '/groups/$id/messages',
      body: {
        'type': type,
        'clientId': clientId,
        'mediaPath': ?mediaPath,
        'replyToMessageId': ?replyToMessageId,
        'quickType': quickType,
        'text': text,
        'lat': lat,
        'lng': lng,
        'placeName': placeName,
      },
    ),
  );

  /// Shares the trip's live position with the group (null detaches).
  Future<dynamic> attachTripToGroup(String tripId, String? groupId) =>
      _request('PUT', '/trips/$tripId/group', body: {'groupId': groupId});
  Future<List<Map<String, dynamic>>> getNearbyPlaces({
    required double lat,
    required double lng,
    required String type,
    int radiusMeters = 5000,
    int limit = 10,
  }) async {
    final query = Uri(
      queryParameters: {
        'lat': '$lat',
        'lng': '$lng',
        'type': type,
        'radius': '$radiusMeters',
        'limit': '$limit',
      },
    ).query;
    return _list(await _request('GET', '/places/nearby?$query'));
  }

  // ---------- Telemetry

  Future<void> addPoints(String tripId, List<Map<String, dynamic>> points) =>
      _request('POST', '/trips/$tripId/points', body: {'points': points});

  Future<Map<String, dynamic>?> heartbeat(
    String tripId, {
    required double lat,
    required double lng,
    double? speed,
    int? battery,
    required bool networkOk,
  }) async {
    final response = await _request(
      'POST',
      '/trips/$tripId/heartbeat',
      body: {
        'lat': lat,
        'lng': lng,
        'speed': speed,
        'battery': battery,
        'networkOk': networkOk,
      },
    );
    return response is Map && response['group'] is Map
        ? _map(response['group'])
        : null;
  }

  Future<Map<String, dynamic>> createTrackingLink(String tripId) async =>
      _map(await _request('POST', '/trips/$tripId/tracking-link'));

  Future<Map<String, dynamic>> getPublicTracking(String token) async => _map(
    await _request(
      'GET',
      '/public/track/${Uri.encodeComponent(token)}',
      anonymous: true,
    ),
  );

  Future<Map<String, dynamic>> getPublicTrackingRoute(String token) async =>
      _map(
        await _request(
          'GET',
          '/public/track/${Uri.encodeComponent(token)}/route',
          anonymous: true,
        ),
      );
}
