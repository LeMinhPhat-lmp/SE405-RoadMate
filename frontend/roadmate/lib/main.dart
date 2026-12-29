import 'dart:async';
import 'dart:convert';
import 'dart:io';
import 'dart:math' as math;
import 'dart:typed_data';
import 'dart:ui'
    as ui
    show Image, ImageByteFormat, Path, PictureRecorder, instantiateImageCodec;

import 'package:signalr_netcore/ihub_protocol.dart' show MessageHeaders;
import 'package:signalr_netcore/signalr_client.dart' as signalr;
import 'package:video_player/video_player.dart';
import 'package:firebase_auth/firebase_auth.dart';
import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:flutter_local_notifications/flutter_local_notifications.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:flutter_markdown_plus/flutter_markdown_plus.dart';
import 'package:flutter_tts/flutter_tts.dart';
import 'package:geolocator/geolocator.dart';
import 'package:image_picker/image_picker.dart';
import 'package:battery_plus/battery_plus.dart';
import 'package:connectivity_plus/connectivity_plus.dart';
import 'package:flutter/foundation.dart' show kIsWeb, ValueListenable;
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:http/http.dart' as http;
import 'package:latlong2/latlong.dart';
import 'package:sensors_plus/sensors_plus.dart';
import 'package:share_plus/share_plus.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:url_launcher/url_launcher.dart';
import 'package:vibration/vibration.dart';
import 'package:wakelock_plus/wakelock_plus.dart';

import 'services/crash_detection_service.dart';
export 'services/crash_detection_service.dart';

part 'widgets/api_views.dart';
part 'widgets/trip_gallery.dart';
part 'features/community/comments.dart';
part 'features/inventory/inventory_page.dart';
part 'features/community/community_page.dart';
part 'features/community/social.dart';
part 'features/community/public_groups.dart';
part 'features/journal/media.dart';
part 'features/trips/trip_tools.dart';
part 'features/group/chat_connection.dart';
part 'services/firebase_bridge.dart';
part 'services/roadmate_api.dart';
part 'services/mobile_config.dart';
part 'services/geo_utils.dart';
part 'services/ride_guidance.dart';
part 'services/trip_tracker.dart';
part 'services/crash_incident.dart';
part 'services/idle_detection_service.dart';
part 'services/sos_service.dart';
part 'services/trip_runtime.dart';
part 'app/roadmate_theme.dart';
part 'app/roadmate_app.dart';
part 'features/auth/auth_page.dart';
part 'features/trips/trip_planner_page.dart';
part 'features/trips/place_search_page.dart';
part 'features/trips/trip_safety_page.dart';
part 'features/home/home_page.dart';
part 'features/assistant/assistant_page.dart';
part 'features/assistant/chat_models.dart';
part 'features/assistant/chat_history.dart';
part 'features/trips/trips_page.dart';
part 'features/trips/shared_trip_page.dart';
part 'features/trips/tracking_map.dart';
part 'features/trips/ack_page.dart';
part 'features/navigation/navigation_page.dart';
part 'features/navigation/ride_map.dart';
part 'features/weather/trip_weather_page.dart';
part 'features/navigation/utility_page.dart';
part 'features/safety/crash_alert_page.dart';
part 'features/safety/alert_active_page.dart';
part 'features/safety/sos_page.dart';
part 'features/safety/idle_check_page.dart';
part 'features/safety/rest_mode_page.dart';
part 'features/safety/debug_simulator_page.dart';
part 'features/safety/sensor_monitor_page.dart';
part 'features/journal/journal_page.dart';
part 'features/journal/journal_detail_page.dart';
part 'features/journal/trip_summary_page.dart';
part 'features/journal/memory_capture.dart';
part 'features/group/group_logic.dart';
part 'features/group/group_route.dart';
part 'features/group/groups_page.dart';
part 'features/group/group_room_page.dart';
part 'features/group/group_chat_page.dart';
part 'features/contacts/contacts_page.dart';
part 'features/contacts/contact_form_page.dart';
part 'features/profile/profile_page.dart';
part 'features/profile/avatar.dart';
part 'features/profile/personal_info_page.dart';
part 'features/profile/medical_info_page.dart';
part 'features/profile/settings_page.dart';
part 'widgets/common_widgets.dart';
part 'widgets/journey_art.dart';
part 'widgets/map_surface.dart';

const trackingOnly = bool.fromEnvironment('ROAD_MATE_TRACKING_ONLY');

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  MobileConfig? config;
  if (!kIsWeb && (Platform.isAndroid || Platform.isIOS)) {
    try {
      config = await MobileConfig.load(rootBundle);
    } on FormatException catch (error) {
      runApp(
        MaterialApp(
          home: Scaffold(
            body: SafeArea(
              child: Center(
                child: Padding(
                  padding: const EdgeInsets.all(24),
                  child: Text('Kiểm tra config/.env\n${error.message}'),
                ),
              ),
            ),
          ),
        ),
      );
      return;
    }
  }
  if (!trackingOnly &&
      trackingTokenFromUri(Uri.base) == null &&
      !isAckLink(Uri.base)) {
    await FirebaseBridge.initialize();
  }
  unawaited(RoadMateApp.loadThemeMode());
  runApp(
    RoadMateApp(
      api: RoadMateApi(
        http.Client(),
        baseUrl: config?.apiUrl ?? apiBaseUrl,
        trackingOrigin: config?.trackingOrigin,
      ),
    ),
  );
}
