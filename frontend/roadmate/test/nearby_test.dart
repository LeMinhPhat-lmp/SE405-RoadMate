import 'dart:async';
import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:latlong2/latlong.dart';
import 'package:roadmate/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

void main() {
  testWidgets('empty search expands radius and remembers it', (tester) async {
    SharedPreferences.setMockInitialValues({});
    final radii = <String?>[];
    final api = RoadMateApi(
      MockClient((r) async {
        radii.add(r.url.queryParameters['radius']);
        return http.Response('[]', 200);
      }),
    );
    final page = MaterialApp(
      home: UtilityPage(api: api, current: const LatLng(10.79, 106.7)),
    );
    await tester.pumpWidget(page);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Mở rộng đến 10 km'));
    await tester.pumpAndSettle();
    expect(find.textContaining('bán kính 10 km'), findsOneWidget);
    await tester.pumpWidget(const SizedBox());
    await tester.pumpWidget(page);
    await tester.pumpAndSettle();
    expect(radii, ['5000', '10000', '10000']);
  });

  testWidgets('late fuel search cannot replace selected repair results', (
    tester,
  ) async {
    SharedPreferences.setMockInitialValues({});
    final fuel = Completer<http.Response>();
    http.Response place(String name) => http.Response(
      jsonEncode([
        {'name': name, 'lat': 10.8, 'lng': 106.72, 'distanceM': 330},
      ]),
      200,
    );
    final api = RoadMateApi(
      MockClient((r) async {
        expect(r.url.queryParameters['lat'], '10.79');
        return r.url.queryParameters['type'] == 'repair'
            ? place('Garage')
            : fuel.future;
      }),
    );
    await tester.pumpWidget(
      MaterialApp(
        theme: RoadMateTheme.dark(),
        home: UtilityPage(api: api, current: const LatLng(10.79, 106.7)),
      ),
    );
    await tester.pump();
    await tester.tap(find.text('Sửa xe'));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 300));
    expect(find.text('Garage'), findsOneWidget);
    fuel.complete(place('Fuel'));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 300));
    expect(find.text('Garage'), findsOneWidget);
    expect(find.text('Fuel'), findsNothing);
    await tester.pumpWidget(const SizedBox());
  });
}
