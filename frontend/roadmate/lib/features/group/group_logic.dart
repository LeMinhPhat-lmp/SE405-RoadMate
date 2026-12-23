part of '../../main.dart';

/// Preset group messages. Keys are the backend `quickType` values.
class QuickMessage {
  const QuickMessage(this.type, this.label, this.emoji);
  final String type;
  final String label;
  final String emoji;

  static const all = [
    QuickMessage('rest', 'Dừng nghỉ', '☕'),
    QuickMessage('out_of_fuel', 'Hết xăng', '⛽'),
    QuickMessage('need_help', 'Cần hỗ trợ', '🆘'),
    QuickMessage('police', 'Có CSGT', '🚓'),
  ];

  static QuickMessage? of(String? type) {
    for (final message in all) {
      if (message.type == type) return message;
    }
    return null;
  }
}

/// Same thresholds as the backend group monitor (section "Groups").
class GroupRules {
  static const stragglerMeters = 2000;
  static const locationFresh = Duration(minutes: 2);

  static bool isLeader(Map<String, dynamic> member) =>
      member['role'] == 'leader';

  static DateTime? locationTime(Map<String, dynamic> member) =>
      parseTime(member['locationUpdatedAt']);

  static bool hasLocation(Map<String, dynamic> member) =>
      member['lat'] != null && member['lng'] != null;

  static bool isVisible(Map<String, dynamic> member, DateTime now) {
    final updated = locationTime(member);
    return hasLocation(member) &&
        updated != null &&
        now.difference(updated) <= const Duration(minutes: 5);
  }

  /// Position known and recent enough to trust.
  static bool isFresh(Map<String, dynamic> member, DateTime now) {
    final updated = locationTime(member);
    return hasLocation(member) &&
        updated != null &&
        now.difference(updated) <= locationFresh;
  }

  /// Instantaneous distance only. The server decides sustained separation.
  static bool isStraggler(Map<String, dynamic> member, DateTime now) {
    if (isLeader(member) || !isFresh(member, now)) return false;
    final distance = (member['distanceToLeaderMeters'] as num?)?.toInt();
    return distance != null && distance > stragglerMeters;
  }

  static List<Map<String, dynamic>> distantRiders(
    List<Map<String, dynamic>> members,
    DateTime now,
    Object? status,
  ) {
    final leader = leaderOf(members);
    if (status != 'riding' || leader == null || !isFresh(leader, now)) {
      return const [];
    }
    return members.where((m) => isStraggler(m, now)).toList();
  }

  static Map<String, dynamic>? leaderOf(List<Map<String, dynamic>> members) {
    for (final member in members) {
      if (isLeader(member)) return member;
    }
    return null;
  }
}

String groupStatusLabel(String? status) => switch (status) {
  'riding' => 'đang chạy',
  'closed' => 'đã kết thúc',
  _ => 'chờ xuất phát',
};

/// "vừa xong", "5 phút trước", "2 giờ trước".
String formatAgo(DateTime? time, DateTime now) {
  if (time == null) return 'chưa có vị trí';
  final elapsed = now.difference(time);
  if (elapsed.inMinutes < 1) return 'vừa xong';
  if (elapsed.inHours < 1) return '${elapsed.inMinutes} phút trước';
  if (elapsed.inDays < 1) return '${elapsed.inHours} giờ trước';
  return '${elapsed.inDays} ngày trước';
}

/// "00:42:18" until departure, null when the time has passed or is unset.
String? departCountdown(DateTime? departAt, DateTime now) {
  if (departAt == null) return null;
  final left = departAt.difference(now);
  if (left.isNegative) return null;
  final hours = left.inHours;
  final minutes = left.inMinutes % 60;
  final seconds = left.inSeconds % 60;
  String two(int value) => value.toString().padLeft(2, '0');
  return '${two(hours)}:${two(minutes)}:${two(seconds)}';
}

List<Map<String, dynamic>> groupMembers(Map<String, dynamic>? group) =>
    ((group?['members'] as List?) ?? const [])
        .map((item) => Map<String, dynamic>.from(item as Map))
        .toList();

String groupInviteText(Map<String, dynamic> group) =>
    'Tham gia nhóm "${group['name']}" trên RoadMate: mở tab Nhóm và nhập mã '
    '${group['code']}';

/// Both the GET and heartbeat return the same member DTOs. A last known
/// position does not imply a rider is still sharing.
class RideMembers {
  RideMembers(Map<String, dynamic>? snapshot, String? myId, this.now) {
    members = groupMembers(snapshot);
    distant = GroupRules.distantRiders(members, now, snapshot?['status']);
    others = members
        .where(
          (m) =>
              myId != null &&
              m['userId'] != myId &&
              GroupRules.isVisible(m, now),
        )
        .toList();
    closed = snapshot?['status'] == 'closed';
  }

  late final bool closed;
  final DateTime now;
  late final List<Map<String, dynamic>> members, others, distant;
  String get summary {
    if (closed) return 'Đoàn đã kết thúc · Đang ngắt chia sẻ';
    if (members.isEmpty) return 'Cả đoàn · Đang kết nối';
    final recent = members.where((m) => GroupRules.isFresh(m, now)).length;
    final warning = distant.isEmpty
        ? ''
        : '\n${distant.first['name']} cách trưởng đoàn > 2 km';
    return 'Cả đoàn · $recent/${members.length} vị trí mới$warning';
  }
}
