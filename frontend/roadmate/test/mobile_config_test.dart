import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:roadmate/main.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  test('mobile asset loading works with or without local overrides', () async {
    final manifest = await AssetManifest.loadFromAssetBundle(rootBundle);
    final source = manifest.listAssets().contains('config/.env')
        ? await rootBundle.loadString('config/.env')
        : '';
    final actual = await MobileConfig.load(rootBundle);
    final expected = MobileConfig.parse(source);
    expect(actual.apiUrl, expected.apiUrl);
    expect(actual.trackingOrigin, expected.trackingOrigin);
  });

  test('no file keeps the deployed API and server tracking link', () {
    final config = MobileConfig.parse(
      '',
      apiOverride: null,
      viewerOverride: null,
    );
    expect(config.apiUrl, apiBaseUrl);
    expect(trackingShareUrl('server', viewer: config.trackingOrigin), 'server');
  });

  test('local URLs support comments, quotes and Windows line endings', () {
    final config = MobileConfig.parse(
      '# development\r\nROAD_MATE_API_URL = "http://10.0.2.2:5000/api/v1"\r\n'
      'ROAD_MATE_TRACKING_ORIGIN=https://viewer.example/',
      apiOverride: null,
      viewerOverride: null,
    );
    expect(config.apiUrl, 'http://10.0.2.2:5000/api/v1');
    const path = '/track/abcdef0123456789abcdef0123456789';
    expect(
      trackingShareUrl(
        'https://old.example$path',
        viewer: config.trackingOrigin,
      ),
      'https://viewer.example$path',
    );
  });

  test('explicit flags can override both values and disable rewriting', () {
    final config = MobileConfig.parse(
      'ROAD_MATE_API_URL=https://local.example/api/v1\nROAD_MATE_TRACKING_ORIGIN=https://viewer.example',
      apiOverride: 'https://test.example/api/v1',
      viewerOverride: '',
    );
    expect(config.apiUrl, 'https://test.example/api/v1');
    expect(config.trackingOrigin, isEmpty);
  });

  test('invalid endpoints fail before the app sends requests', () {
    for (final line in [
      'ROAD_MATE_API_URL=/api/v1',
      'ROAD_MATE_TRACKING_ORIGIN=https://site.example/track',
      'ROAD_MATE_TRACKING_ORIGIN=http://site.example',
    ]) {
      expect(
        () => MobileConfig.parse(line, apiOverride: null, viewerOverride: null),
        throwsFormatException,
      );
    }
  });
}
