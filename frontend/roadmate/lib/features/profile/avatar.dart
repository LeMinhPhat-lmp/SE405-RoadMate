part of '../../main.dart';

class AvatarPhotos {
  const AvatarPhotos();

  Future<Uint8List?> pick(ImageSource source) async {
    final file = await ImagePicker().pickImage(
      source: source,
      preferredCameraDevice: CameraDevice.front,
      maxWidth: 1600,
      maxHeight: 1600,
      requestFullMetadata: false,
    );
    if (file == null) return null;
    if (await file.length() > 12 * 1024 * 1024) {
      throw 'Vui lòng chọn ảnh dưới 12 MB.';
    }
    return file.readAsBytes();
  }
}

Future<void> _viewAvatar(BuildContext context, String url) => _open(
  context,
  Scaffold(
    backgroundColor: Colors.black,
    appBar: AppBar(
      backgroundColor: Colors.black,
      title: const Text('Ảnh đại diện'),
    ),
    body: InteractiveViewer(
      maxScale: 5,
      child: Center(
        child: Image.network(
          url,
          width: double.infinity,
          fit: BoxFit.contain,
          loadingBuilder: (_, child, progress) =>
              progress == null ? child : const CircularProgressIndicator(),
          errorBuilder: (_, _, _) => const Text(
            'Không thể tải ảnh đại diện.',
            style: TextStyle(color: Colors.white),
          ),
        ),
      ),
    ),
  ),
);

enum _PhotoAction { view, library, camera, remove }

class EditableAvatar extends StatefulWidget {
  const EditableAvatar({
    required this.api,
    required this.name,
    required this.url,
    required this.onChanged,
    this.radius = 28,
    this.photos = const AvatarPhotos(),
    super.key,
  });
  final RoadMateApi api;
  final String name;
  final String? url;
  final double radius;
  final ValueChanged<String?> onChanged;
  final AvatarPhotos photos;
  @override
  State<EditableAvatar> createState() => _EditableAvatarState();
}

class _EditableAvatarState extends State<EditableAvatar> {
  bool busy = false;

  Future<void> _edit() async {
    final uid = FirebaseBridge.available
        ? FirebaseAuth.instance.currentUser?.uid
        : null;
    final previous = widget.url;
    final action = await showModalBottomSheet<_PhotoAction>(
      context: context,
      showDragHandle: true,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (ctx) {
        Widget option(
          _PhotoAction value,
          IconData icon,
          String label, {
          Color? color,
        }) => ListTile(
          leading: _IconTile(icon, color: color),
          title: Text(label, style: TextStyle(color: color)),
          onTap: () => Navigator.pop(ctx, value),
        );
        return SafeArea(
          child: SingleChildScrollView(
            padding: const EdgeInsets.fromLTRB(8, 0, 8, 12),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Text('Ảnh đại diện', style: Theme.of(ctx).textTheme.titleLarge),
                const SizedBox(height: 12),
                if (previous != null)
                  option(_PhotoAction.view, Icons.zoom_in, 'Xem ảnh đại diện'),
                option(
                  _PhotoAction.library,
                  Icons.photo_library_outlined,
                  'Chọn ảnh từ thư viện',
                ),
                if (kIsWeb ||
                    Theme.of(ctx).platform == TargetPlatform.android ||
                    Theme.of(ctx).platform == TargetPlatform.iOS)
                  option(
                    _PhotoAction.camera,
                    Icons.photo_camera_outlined,
                    'Chụp ảnh mới',
                  ),
                if (previous != null)
                  option(
                    _PhotoAction.remove,
                    Icons.delete_outline,
                    'Xoá ảnh đại diện',
                    color: Theme.of(ctx).colorScheme.error,
                  ),
              ],
            ),
          ),
        );
      },
    );
    if (!mounted || action == null) return;
    if (action == _PhotoAction.view) {
      await _viewAvatar(context, previous!);
      return;
    }

    final api = widget.api;
    final photos = widget.photos;
    try {
      Uint8List? png;
      if (action == _PhotoAction.remove) {
        if (!await _confirm(
          context,
          'Xoá ảnh đại diện?',
          'Xoá',
          detail: 'Tên viết tắt của bạn sẽ hiển thị thay cho ảnh.',
        )) {
          return;
        }
      } else {
        final bytes = await photos.pick(
          action == _PhotoAction.camera
              ? ImageSource.camera
              : ImageSource.gallery,
        );
        if (!mounted || bytes == null) return;
        png = await Navigator.push<Uint8List>(
          context,
          MaterialPageRoute(builder: (_) => _AvatarCrop(bytes)),
        );
        if (png == null) return;
      }
      if (!mounted) return;
      if (FirebaseBridge.available &&
          (uid == null || uid != FirebaseAuth.instance.currentUser?.uid)) {
        throw 'Tài khoản đã thay đổi. Hãy mở lại hồ sơ.';
      }
      setState(() => busy = true);
      final next = await api.saveAvatar(png);
      if (mounted) {
        widget.onChanged(next);
        _notice(
          context,
          next == null ? 'Đã xoá ảnh đại diện' : 'Đã cập nhật ảnh đại diện',
        );
      }
    } on FirebaseException {
      if (mounted) {
        _notice(context, 'Không xác thực được tài khoản. Hãy đăng nhập lại.');
      }
    } on RoadMateApiException catch (e) {
      if (!mounted) return;
      final message = switch (e.code) {
        'STORAGE_NOT_CONFIGURED' =>
          'Máy chủ chưa cấu hình kho lưu ảnh. Hãy liên hệ quản trị viên.',
        _ when e.statusCode == 404 || e.statusCode == 405 =>
          'Máy chủ chưa hỗ trợ tải ảnh đại diện. Hãy cập nhật API.',
        _ when e.isNetworkError => 'Chưa nhận được xác nhận từ máy chủ. Hãy tải lại hồ sơ trước khi thử lại.',
        _ => e.message,
      };
      _notice(context, message);
    } on PlatformException catch (e) {
      if (mounted) {
        _notice(
          context,
          e.code.contains('denied')
              ? 'Hãy cấp quyền truy cập ảnh hoặc camera trong cài đặt.'
              : 'Không mở được camera hoặc thư viện ảnh.',
        );
      }
    } catch (e) {
      if (mounted) {
        _notice(
          context,
          e is String ? e : 'Không thể cập nhật ảnh đại diện. Hãy thử lại.',
        );
      }
    } finally {
      if (mounted && busy) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final colors = Theme.of(context).colorScheme;
    return IconButton(
      tooltip: 'Thay đổi ảnh đại diện',
      onPressed: busy ? null : _edit,
      padding: EdgeInsets.zero,
      icon: Stack(
        children: [
          InitialAvatar(widget.name, radius: widget.radius),
          if (widget.url != null)
            Positioned.fill(
              child: ClipOval(
                child: Image.network(
                  widget.url!,
                  fit: BoxFit.cover,
                  errorBuilder: (_, _, _) => const SizedBox.shrink(),
                ),
              ),
            ),
          if (busy)
            const Positioned.fill(
              child: CircularProgressIndicator(strokeWidth: 3),
            )
          else
            Positioned(
              bottom: 0,
              right: 0,
              child: Container(
                padding: const EdgeInsets.all(4),
                decoration: BoxDecoration(
                  shape: BoxShape.circle,
                  color: colors.primary,
                  border: Border.all(width: 2, color: colors.surface),
                ),
                child: Icon(
                  Icons.camera_alt_rounded,
                  size: 15,
                  color: colors.onPrimary,
                ),
              ),
            ),
        ],
      ),
    );
  }
}

/// The square inside the viewer is exactly what gets uploaded, without source metadata.
class _AvatarCrop extends StatefulWidget {
  const _AvatarCrop(this.bytes);
  final Uint8List bytes;

  @override
  State<_AvatarCrop> createState() => _AvatarCropState();
}

class _AvatarCropState extends State<_AvatarCrop> {
  static const side = 300.0;
  final transform = TransformationController();
  ui.Image? image;
  String? error;
  bool exporting = false;
  double get scale => side / math.min(image!.width, image!.height);

  @override
  void initState() {
    super.initState();
    _decode();
  }

  Future<void> _decode() async {
    try {
      final codec = await ui.instantiateImageCodec(widget.bytes);
      try {
        final decoded = (await codec.getNextFrame()).image;
        if (!mounted) {
          decoded.dispose();
          return;
        }
        setState(() {
          image = decoded;
          transform.value = Matrix4.translationValues(
            (side - decoded.width * scale) / 2,
            (side - decoded.height * scale) / 2,
            0,
          );
        });
      } finally {
        codec.dispose();
      }
    } catch (_) {
      if (mounted) {
        setState(() => error = 'Không đọc được ảnh. Vui lòng chọn ảnh khác.');
      }
    }
  }

  @override
  void dispose() {
    transform.dispose();
    image?.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    setState(() => exporting = true);
    try {
      const pixels = 512;
      final source = Rect.fromPoints(
        transform.toScene(Offset.zero) / scale,
        transform.toScene(const Offset(side, side)) / scale,
      );
      final recorder = ui.PictureRecorder();
      Canvas(recorder).drawImageRect(
        image!,
        source,
        const Rect.fromLTWH(0, 0, 512, 512),
        Paint()..filterQuality = FilterQuality.high,
      );
      final picture = recorder.endRecording();
      try {
        final cropped = await picture.toImage(pixels, pixels);
        try {
          final data = await cropped.toByteData(format: ui.ImageByteFormat.png);
          if (mounted) Navigator.pop(context, data!.buffer.asUint8List());
        } finally {
          cropped.dispose();
        }
      } finally {
        picture.dispose();
      }
    } catch (_) {
      if (mounted) {
        setState(() {
          error = 'Không thể xử lý ảnh. Vui lòng chọn ảnh khác.';
          exporting = false;
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Ảnh đại diện mới')),
    body: SafeArea(
      child: Center(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(20),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              if (error != null)
                ErrorBanner(error!)
              else if (image == null)
                const CircularProgressIndicator()
              else ...[
                FittedBox(
                  fit: BoxFit.scaleDown,
                  child: SizedBox.square(
                    dimension: side,
                    child: Stack(
                      fit: StackFit.expand,
                      children: [
                        InteractiveViewer(
                          constrained: false,
                          maxScale: 6,
                          transformationController: transform,
                          child: RawImage(
                            image: image,
                            width: image!.width * scale,
                            height: image!.height * scale,
                            fit: BoxFit.fill,
                          ),
                        ),
                        IgnorePointer(
                          child: DecoratedBox(
                            decoration: BoxDecoration(
                              shape: BoxShape.circle,
                              border: Border.all(color: Colors.white, width: 2),
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
                const SizedBox(height: 16),
                const Text(
                  'Kéo và phóng to để căn chỉnh ảnh.',
                  textAlign: TextAlign.center,
                ),
                const SizedBox(height: 6),
                Text(
                  'Ảnh vuông sẽ hiển thị trên hồ sơ công khai.',
                  style: Theme.of(context).textTheme.bodySmall,
                  textAlign: TextAlign.center,
                ),
                const SizedBox(height: 22),
                FilledButton.icon(
                  onPressed: exporting ? null : _save,
                  icon: const Icon(Icons.check),
                  label: const Text('Dùng ảnh này'),
                ),
              ],
              TextButton(
                onPressed: () => Navigator.pop(context),
                child: const Text('Huỷ'),
              ),
            ],
          ),
        ),
      ),
    ),
  );
}
