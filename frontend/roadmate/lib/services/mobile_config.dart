part of '../main.dart';

/// Optional public endpoints for Android and iOS. Explicit build flags win.
class MobileConfig {
  const MobileConfig(this.apiUrl, this.trackingOrigin);
  final String apiUrl;
  final String trackingOrigin;

  static const path = 'config/.env';

  static Future<MobileConfig> load(AssetBundle bundle) async {
    final manifest = await AssetManifest.loadFromAssetBundle(bundle);
    return parse(
      manifest.listAssets().contains(path) ? await bundle.loadString(path) : '',
    );
  }

  static MobileConfig parse(
    String text, {
    String? apiOverride = const bool.hasEnvironment('ROAD_MATE_API_URL')
        ? const String.fromEnvironment('ROAD_MATE_API_URL')
        : null,
    String? viewerOverride =
        const bool.hasEnvironment('ROAD_MATE_TRACKING_ORIGIN')
        ? const String.fromEnvironment('ROAD_MATE_TRACKING_ORIGIN')
        : null,
  }) {
    final values = <String, String>{};
    for (final raw in const LineSplitter().convert(text)) {
      final line = raw.trim();
      if (line.isEmpty || line.startsWith('#')) continue;
      final split = line.indexOf('=');
      if (split < 1) throw const FormatException('Dùng định dạng TÊN=giá_trị.');
      final key = line.substring(0, split).trim();
      var value = line.substring(split + 1).trim();
      if (value.length >= 2 &&
          (value.startsWith('"') || value.startsWith("'")) &&
          value.endsWith(value[0])) {
        value = value.substring(1, value.length - 1).trim();
      }
      values[key] = value;
    }
    final api = apiOverride ?? values['ROAD_MATE_API_URL'] ?? apiBaseUrl;
    final viewer = viewerOverride ?? values['ROAD_MATE_TRACKING_ORIGIN'] ?? '';
    final uri = Uri.tryParse(api);
    if (uri == null ||
        !['http', 'https'].contains(uri.scheme) ||
        uri.host.isEmpty ||
        uri.userInfo.isNotEmpty ||
        uri.hasQuery ||
        uri.hasFragment ||
        !RegExp(r'/api/v1/?$').hasMatch(uri.path)) {
      throw const FormatException(
        'ROAD_MATE_API_URL cần URL đầy đủ kết thúc bằng /api/v1.',
      );
    }
    if (viewer.isNotEmpty) _viewerOrigin(viewer);
    return MobileConfig(api, viewer);
  }
}
