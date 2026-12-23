part of '../../main.dart';

typedef ChatPage<T> = ({List<T> items, String? nextCursor});
typedef ChatReply = ({
  ChatSession session,
  ChatMessage user,
  ChatMessage assistant,
});

class ChatSession {
  ChatSession.fromJson(Map<String, dynamic> json)
    : id = json['id'] as String,
      title = json['title'] as String,
      tripId = json['tripId'] as String?,
      lastMessageAt = DateTime.parse(json['lastMessageAt'] as String);

  final String id;
  final String title;
  final String? tripId;
  final DateTime lastMessageAt;
}

class ChatMessage {
  ChatMessage.fromJson(Map<String, dynamic> json)
    : content = json['content'] as String,
      fromUser = json['role'] == 'user';

  final String content;
  final bool fromUser;
}
