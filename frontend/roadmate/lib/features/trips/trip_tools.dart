part of '../../main.dart';

class _AlertHistory extends StatelessWidget {
  const _AlertHistory(this.api, this.id);
  final RoadMateApi api;
  final String id;
  static const status = {
    'pending': 'Đang chờ',
    'sent': 'Đã gửi',
    'resolved': 'Đã xử lý',
    'cancelled': 'Đã huỷ',
  };
  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Lịch sử cảnh báo')),
    body: _PagedList(api, '/trips/$id/alerts/paged', (item, _) {
      final date = parseTime(item['createdAt']);
      return Card(
        child: ExpansionTile(
          title: Text(alertTypeLabel(item['type'])),
          subtitle: Text(
            _joined([
              status[item['status']],
              if (date != null) '${formatClock(date)} · ${formatDate(date)}',
            ]),
          ),
          children: [
            ListTile(
              title: Text('${item['lat']}, ${item['lng']}'),
              subtitle: Text(
                _joined([
                  if (item['battery'] != null) 'Pin ${item['battery']}%',
                  '${item['repeatCount']} lần nhắc',
                  '${_rows(item['acks']).where((ack) => ack['ackedAt'] != null).length} xác nhận',
                  item['resolvedBy'],
                ]),
              ),
            ),
          ],
        ),
      );
    }, empty: 'Chuyến đi chưa có cảnh báo.'),
  );
}

Future<void> _pointWeather(BuildContext context, RoadMateApi api) async {
  final place = await PlaceSearchPage.pick(context, api, 'Thời tiết ở đâu?');
  if (place == null || !context.mounted) return;
  await _open(
    context,
    Scaffold(
      appBar: AppBar(title: const Text('Thời tiết tại điểm')),
      body: _Remote<_Json>(
        () async => await api._request(
          'GET',
          _query('/weather', {'lat': place['lat'], 'lng': place['lng']}),
        ),
        (weather, refresh) => ListView(
          padding: const EdgeInsets.all(14),
          children: [
            _WeatherPointCard(point: {...place, 'weather': weather}),
            TextButton(onPressed: refresh, child: const Text('Cập nhật')),
          ],
        ),
      ),
    ),
  );
}

class _RoadInfo extends StatelessWidget {
  const _RoadInfo(this.runtime);
  final TripRuntime runtime;
  Future<_Json> _load() async {
    final origin = runtime.latestPoint;
    if (origin == null) throw 'Đang chờ vị trí GPS';
    final point = {'lat': origin.latitude, 'lng': origin.longitude};
    final places = <_Json>[
      for (final stop in runtime.guidance.pendingStops)
        {'name': 'Điểm dừng', 'lat': stop.latitude, 'lng': stop.longitude},
      if (runtime.trip?['destination'] != null) runtime.trip!['destination'],
    ];
    final street = await runtime.api._request(
      'GET',
      _query('/places/street', point),
    );
    if (places.isEmpty) return {'street': street};
    final matrix = await runtime.api._request(
      'POST',
      '/routes/matrix',
      body: {
        'origins': [point],
        'destinations': [
          for (final place in places)
            {'lat': place['lat'], 'lng': place['lng']},
        ],
        'vehicle': 'motorbike',
      },
    );
    return {'street': street, 'places': places, 'times': matrix['rows'][0]};
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Vị trí và khoảng cách')),
    body: _Remote<_Json>(_load, (data, refresh) {
      final places = _rows(data['places']);
      final times = _rows(data['times']);
      return ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Text(
            data['street']['name'] ?? '',
            style: Theme.of(context).textTheme.headlineSmall,
          ),
          Text(data['street']['address'] ?? ''),
          const SectionLabel('Đi thẳng từ vị trí hiện tại'),
          for (int i = 0; i < math.min(places.length, times.length); i++)
            ListTile(
              leading: CircleAvatar(child: Text('${i + 1}')),
              title: Text(places[i]['name']),
              subtitle: Text(
                times[i]['distanceM'] == null || times[i]['durationS'] == null
                    ? 'Chưa có lộ trình'
                    : '${formatDistance(times[i]['distanceM'])} · ${formatMinutes(times[i]['durationS'] / 60)}',
              ),
            ),
          TextButton(onPressed: refresh, child: const Text('Cập nhật')),
        ],
      );
    }),
  );
}

Future<void> _extendReturn(
  BuildContext context,
  TripRuntime runtime,
  String id,
) async {
  final now = DateTime.now();
  final old = parseTime(runtime.trip?['expectedReturnTime']);
  final initial = old != null && old.isAfter(now)
      ? old
      : now.add(const Duration(hours: 1));
  final day = await showDatePicker(
    context: context,
    initialDate: initial,
    firstDate: now,
    lastDate: DateTime(initial.year + 2),
  );
  if (day == null || !context.mounted) return;
  final time = await showTimePicker(
    context: context,
    initialTime: TimeOfDay.fromDateTime(initial),
  );
  if (time == null || !context.mounted) return;
  final date = DateTime(day.year, day.month, day.day, time.hour, time.minute);
  if (!date.isAfter(DateTime.now())) {
    _notice(context, 'Chọn giờ về trong tương lai');
    return;
  }
  try {
    final value = date.toUtc().toIso8601String();
    await runtime.api._request(
      'PUT',
      '/trips/$id/expected-return',
      body: {'expectedReturnTime': value},
    );
    runtime.updateActiveTrip(id, {'expectedReturnTime': value});
    if (context.mounted) {
      _notice(context, 'Giờ về mới · ${formatClock(date)} ${formatDate(date)}');
    }
  } catch (e) {
    if (context.mounted) _notice(context, e);
  }
}
