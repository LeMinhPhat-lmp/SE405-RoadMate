part of '../../main.dart';

extension _MediaUploads on RoadMateApi {
  Future<String> uploadFile(String path, XFile file, {String? kind}) async {
    final name = file.name.toLowerCase();
    final mime = kind == 'video'
        ? (name.endsWith('.mov') ? 'video/quicktime' : 'video/mp4')
        : name.endsWith('.png')
        ? 'image/png'
        : name.endsWith('.webp')
        ? 'image/webp'
        : 'image/jpeg';
    final bytes = await file.length();
    final upload = await _request(
      'POST',
      path,
      body: {
        'kind': ?kind,
        'contentType': file.mimeType ?? mime,
        'sizeBytes': bytes,
      },
    );
    final uri = Uri.parse(upload['uploadUrl']);
    final headers = Map<String, String>.from(upload['headers'] ?? {});
    final http.BaseRequest request;
    if (kIsWeb) {
      request = http.Request(upload['method'], uri)
        ..bodyBytes = await file.readAsBytes();
    } else {
      request = _FileUpload(upload['method'], uri, file, bytes);
    }
    request.headers.addAll(headers);
    final response = await _client
        .send(request)
        .timeout(const Duration(minutes: 3));
    await response.stream.drain<void>();
    if (response.statusCode < 200 || response.statusCode >= 300) {
      throw 'Tải tệp thất bại (${response.statusCode})';
    }
    return upload['mediaPath'];
  }
}

class _FileUpload extends http.BaseRequest {
  _FileUpload(super.method, super.url, this.file, int bytes) {
    contentLength = bytes;
  }
  final XFile file;
  @override
  http.ByteStream finalize() {
    super.finalize();
    return http.ByteStream(file.openRead());
  }
}

class _CoverPicker extends StatelessWidget {
  const _CoverPicker(this.photo, this.hasCover, this.change);
  final XFile? photo;
  final bool hasCover;
  final ValueChanged<XFile?> change;
  @override
  Widget build(BuildContext context) => ListTile(
    contentPadding: EdgeInsets.zero,
    leading: const Icon(Icons.add_photo_alternate_outlined),
    title: Text(
      photo?.name ?? (hasCover ? 'Đổi ảnh bìa' : 'Chọn ảnh bìa'),
      overflow: TextOverflow.ellipsis,
    ),
    trailing: photo != null || hasCover
        ? IconButton(
            tooltip: 'Bỏ ảnh bìa',
            icon: const Icon(Icons.close),
            onPressed: () => change(null),
          )
        : null,
    onTap: () async {
      try {
        final file = await ImagePicker().pickImage(
          source: ImageSource.gallery,
          maxWidth: 1800,
          imageQuality: 85,
        );
        if (context.mounted && file != null) change(file);
      } catch (e) {
        if (context.mounted) _notice(context, e);
      }
    },
  );
}

Future<bool> _memoryEditor(
  BuildContext context,
  RoadMateApi api,
  String tripId, {
  _Json? entry,
  XFile? video,
}) async {
  String text = entry?['text'] ?? '',
      place = entry?['placeName'] ?? '',
      rating = '${entry?['rating'] ?? ''}',
      mood = entry?['mood'] ?? '';
  String? path = entry?['mediaPath'];
  return _editor(
    context,
    entry == null ? 'Thêm video' : 'Sửa kỷ niệm',
    (_) => [
      if (video != null) Text(video.name),
      _field('Nội dung', text, (v) => text = v, lines: 3),
      _field('Địa điểm', place, (v) => place = v),
      _choice('Cảm xúc', mood, {
        '': 'Không chọn',
        ...moodLabels,
      }, (v) => mood = v),
      _choice('Đánh giá', rating, {
        '': 'Chưa đánh giá',
        for (int i = 1; i <= 5; i++) '$i': '★' * i,
      }, (v) => rating = v),
    ],
    () async {
      if (video != null) {
        path ??= await api.uploadFile(
          '/trips/$tripId/media/upload-url',
          video,
          kind: 'video',
        );
      }
      await api._request(
        entry == null ? 'POST' : 'PUT',
        entry == null ? '/trips/$tripId/memories' : '/memories/${entry['id']}',
        body: {
          'type': entry?['type'] ?? 'video',
          'text': text,
          'mediaPath': path,
          'placeName': place,
          'rating': int.tryParse(rating),
          'mood': mood.isEmpty ? null : mood,
          'lat': entry?['lat'],
          'lng': entry?['lng'],
          'takenAt':
              entry?['takenAt'] ?? DateTime.now().toUtc().toIso8601String(),
        },
      );
    },
  );
}

class _MemoryList extends StatelessWidget {
  const _MemoryList(this.api, this.path, {this.tripId});
  final RoadMateApi api;
  final String path;
  final String? tripId;
  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Kỷ niệm')),
    body: _PagedList(
      api,
      path,
      (e, refresh) => _TimelineEntry(
        entry: e,
        onLongPress: () {},
        onEdit: tripId == null
            ? null
            : () async {
                if (await _memoryEditor(context, api, tripId!, entry: e)) {
                  refresh();
                }
              },
      ),
    ),
  );
}

class _VideoPage extends StatefulWidget {
  const _VideoPage(this.url);
  final String url;
  @override
  State<_VideoPage> createState() => _VideoPageState();
}

class _VideoPageState extends State<_VideoPage> {
  late final player = VideoPlayerController.networkUrl(Uri.parse(widget.url));
  late final Future<void> ready = player.initialize();
  @override
  void dispose() {
    player.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Video kỷ niệm')),
    body: SafeArea(
      child: FutureBuilder<void>(
        future: ready,
        builder: (_, snap) {
          if (snap.hasError) {
            return const Center(
              child: Text('Không mở được video. Hãy tải lại danh sách.'),
            );
          }
          if (snap.connectionState != ConnectionState.done) {
            return const Center(child: CircularProgressIndicator());
          }
          return Column(
            children: [
              Expanded(
                child: Center(
                  child: AspectRatio(
                    aspectRatio: player.value.aspectRatio,
                    child: VideoPlayer(player),
                  ),
                ),
              ),
              VideoProgressIndicator(player, allowScrubbing: true),
              ValueListenableBuilder(
                valueListenable: player,
                builder: (_, value, _) => IconButton.filled(
                  onPressed: value.isPlaying ? player.pause : player.play,
                  icon: Icon(value.isPlaying ? Icons.pause : Icons.play_arrow),
                ),
              ),
            ],
          );
        },
      ),
    ),
  );
}

class _RoutePreview extends StatelessWidget {
  const _RoutePreview(this.line);
  final String line;
  @override
  Widget build(BuildContext context) {
    final points = decodePolyline(line);
    if (points.length < 2) return const SizedBox.shrink();
    return SizedBox(
      height: 210,
      child: _MapSurface(
        mapBuilder: (tiles) => FlutterMap(
          options: MapOptions(
            initialCameraFit: CameraFit.coordinates(
              coordinates: points,
              padding: const EdgeInsets.all(22),
              maxZoom: 16,
            ),
            interactionOptions: const InteractionOptions(
              flags: InteractiveFlag.none,
            ),
          ),
          children: [
            tiles,
            PolylineLayer(
              polylines: [
                Polyline(
                  points: points,
                  color: RoadMateColors.primary,
                  strokeWidth: 5,
                ),
              ],
            ),
            const _MapCredit(),
          ],
        ),
      ),
    );
  }
}
