part of '../main.dart';

String _elapsed(dynamic stamp) {
  final time = parseTime(stamp);
  if (time == null) return '';
  final diff = DateTime.now().difference(time);
  if (diff.inMinutes < 1) return 'Vừa xong';
  if (diff.inHours < 1) return '${diff.inMinutes} phút trước';
  if (diff.inDays < 1) return '${diff.inHours} giờ trước';
  return formatDate(time);
}

class _LoadingCards extends StatelessWidget {
  const _LoadingCards();
  @override
  Widget build(BuildContext context) {
    final color = Theme.of(context).colorScheme.outlineVariant;
    Widget bar(double width, double height) => FractionallySizedBox(
      widthFactor: width,
      child: Container(
        height: height,
        decoration: BoxDecoration(
          color: color,
          borderRadius: BorderRadius.circular(12),
        ),
      ),
    );
    return Semantics(
      label: 'Đang tải',
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          for (var i = 0; i < 2; i++) ...[
            const SizedBox(height: 18),
            bar(.52, 16),
            const SizedBox(height: 12),
            bar(1, 142),
            const SizedBox(height: 10),
            bar(.78, 14),
          ],
        ],
      ),
    );
  }
}

List<String> _photos(_Json trip) => <String>{
  if (trip['coverMediaUrl'] is String) trip['coverMediaUrl'],
  ...?(trip['photoUrls'] as List?)?.whereType<String>(),
}.where((s) => s.isNotEmpty).toList();

class _TripCover extends StatelessWidget {
  const _TripCover(this.trip);
  final _Json trip;
  @override
  Widget build(BuildContext context) {
    final fallback = _Landscape(scene: _sceneFor(trip), compact: true);
    final url = trip['coverMediaUrl'];
    if (url == null) return fallback;
    return Image.network(
      url,
      fit: BoxFit.cover,
      cacheWidth: 720,
      errorBuilder: (_, _, _) => fallback,
    );
  }
}

class _Gallery extends StatefulWidget {
  const _Gallery(
    this.urls, {
    this.start = 0,
    this.fullscreen = false,
    super.key,
  });
  final List<String> urls;
  final int start;
  final bool fullscreen;
  @override
  State<_Gallery> createState() => _GalleryState();
}

class _GalleryState extends State<_Gallery> {
  late int index = widget.start;
  late final controller = PageController(initialPage: index, keepPage: false);
  @override
  void dispose() {
    controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final full = widget.fullscreen;
    return Stack(
      fit: StackFit.expand,
      children: [
        PageView.builder(
          controller: controller,
          itemCount: widget.urls.length,
          onPageChanged: (i) => setState(() => index = i),
          itemBuilder: (context, i) {
            final image = Image.network(
              widget.urls[i],
              fit: full ? BoxFit.contain : BoxFit.cover,
              cacheWidth: full ? null : 1080,
              frameBuilder: (context, child, frame, sync) => sync
                  ? child
                  : AnimatedOpacity(
                      opacity: frame == null ? 0 : 1,
                      duration: const Duration(milliseconds: 180),
                      child: child,
                    ),
              errorBuilder: (_, _, _) => const Center(
                child: Icon(Icons.broken_image_outlined, color: Colors.grey),
              ),
            );
            return full
                ? InteractiveViewer(maxScale: 5, child: image)
                : GestureDetector(
                    onTap: () => _viewPhotos(context, widget.urls, i),
                    child: image,
                  );
          },
        ),
        if (widget.urls.length > 1)
          Positioned(
            right: 12,
            top: 12,
            child: IgnorePointer(
              child: DecoratedBox(
                decoration: BoxDecoration(
                  color: Colors.black54,
                  borderRadius: BorderRadius.circular(24),
                ),
                child: Padding(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 10,
                    vertical: 4,
                  ),
                  child: Text(
                    '${index + 1} / ${widget.urls.length}',
                    style: const TextStyle(
                      color: Colors.white,
                      fontWeight: FontWeight.bold,
                      fontSize: 12,
                    ),
                  ),
                ),
              ),
            ),
          ),
        if (full)
          Positioned(
            top: 6,
            left: 6,
            child: IconButton(
              tooltip: 'Đóng',
              color: Colors.white,
              onPressed: () => Navigator.pop(context),
              icon: const Icon(Icons.close),
            ),
          ),
      ],
    );
  }
}

Future<void> _viewPhotos(
  BuildContext context,
  List<String> urls, [
  int index = 0,
]) => _open(
  context,
  Scaffold(
    backgroundColor: Colors.black,
    body: SafeArea(child: _Gallery(urls, fullscreen: true, start: index)),
  ),
);

/// Only draw an itinerary when a real planned line is available.
class _PostMedia extends StatelessWidget {
  const _PostMedia(this.trip);
  final _Json trip;
  @override
  Widget build(BuildContext context) {
    final photos = _photos(trip);
    final line = trip['plannedPolyline'] as String?;
    if (photos.isEmpty && line != null && decodePolyline(line).length > 1) {
      return IgnorePointer(child: _RoutePreview(line));
    }
    return AspectRatio(
      aspectRatio: photos.isEmpty ? 2.25 : 1.42,
      child: photos.isEmpty
          ? _TripCover(trip)
          : _Gallery(photos, key: ValueKey(photos.first)),
    );
  }
}

class _RiderStats extends StatelessWidget {
  const _RiderStats(this.stats);
  final _Json stats;
  @override
  Widget build(BuildContext context) => Row(
    crossAxisAlignment: CrossAxisAlignment.start,
    children: [
      for (final (label, value) in [
        ('Chuyến đi', stats['publicTripCount'] ?? 0),
        (
          'Quãng đường',
          formatKm(asDouble(stats['totalPublicDistanceKm']) ?? 0),
        ),
        ('Lượt thích', stats['totalLikesReceived'] ?? 0),
      ])
        Expanded(
          child: Column(
            children: [
              FittedBox(
                fit: BoxFit.scaleDown,
                child: Text(
                  '$value',
                  style: Theme.of(context).textTheme.titleLarge,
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
    ],
  );
}
