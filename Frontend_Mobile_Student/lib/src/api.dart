import 'dart:io';

import 'package:dio/dio.dart';
import 'package:dio/io.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_dotenv/flutter_dotenv.dart';
import 'package:shared_preferences/shared_preferences.dart';

class ApiFailure implements Exception {
  ApiFailure(this.message);
  final String message;
  @override
  String toString() => message;
}

class StudentApi {
  StudentApi()
      : dio = Dio(
          BaseOptions(
            baseUrl: dotenv.env['API_BASE_URL'] ?? 'https://10.0.2.2:44311',
            connectTimeout: const Duration(seconds: 12),
            // The current API takes ~25 seconds to prepare some exam payloads
            // on this SQL Server instance. Keep the request alive long enough.
            receiveTimeout: const Duration(seconds: 45),
            sendTimeout: const Duration(seconds: 45),
            headers: {'Content-Type': 'application/json'},
          ),
        ) {
    final apiHost = Uri.parse(dio.options.baseUrl).host;
    if (kDebugMode && apiHost == '10.0.2.2') {
      dio.httpClientAdapter = IOHttpClientAdapter(
        createHttpClient: () {
          final client = HttpClient();
          // Local ASP.NET development certificate is commonly issued to localhost.
          // This exception is debug-only and restricted to the Android emulator host.
          client.badCertificateCallback =
              (certificate, host, port) => host == '10.0.2.2';
          return client;
        },
      );
    }
    dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (options, handler) async {
          final prefs = await SharedPreferences.getInstance();
          final token = prefs.getString('student.accessToken');
          if (token != null) options.headers['Authorization'] = 'Bearer $token';
          handler.next(options);
        },
      ),
    );
  }
  final Dio dio;

  Future<Map<String, dynamic>> _map(Future<Response<dynamic>> request) async {
    try {
      final data = (await request).data;
      if (data is Map<String, dynamic>) {
        if (data['success'] == false) {
          throw ApiFailure(
            data['error']?['message']?.toString() ??
                'Yêu cầu không thành công.',
          );
        }
        final result = data['result'];
        return result is Map<String, dynamic> ? result : data;
      }
      throw ApiFailure('Dữ liệu API không đúng định dạng.');
    } on DioException catch (e) {
      if (e.type == DioExceptionType.connectionTimeout ||
          e.type == DioExceptionType.receiveTimeout ||
          e.type == DioExceptionType.sendTimeout) {
        throw ApiFailure(
          'Kết nối máy chủ quá thời gian. Kiểm tra mạng và thử lại.',
        );
      }
      if (e.type == DioExceptionType.connectionError ||
          e.type == DioExceptionType.badCertificate) {
        throw ApiFailure(
          'Không kết nối được máy chủ. Kiểm tra API_BASE_URL, HTTPS và CORS.',
        );
      }
      if (e.response?.statusCode == 401) {
        final prefs = await SharedPreferences.getInstance();
        await prefs.remove('student.accessToken');
        throw ApiFailure('Phiên đăng nhập hết hạn. Hãy đăng nhập lại.');
      }
      if (e.response?.statusCode == 404) {
        throw ApiFailure('Backend chưa cung cấp endpoint này.');
      }
      throw ApiFailure(
        e.response?.data?['error']?['message']?.toString() ??
            'Lỗi máy chủ (${e.response?.statusCode ?? 'mạng'}).',
      );
    }
  }

  Future<dynamic> _data(Future<Response<dynamic>> request) async {
    try {
      final data = (await request).data;
      if (data is Map && data['success'] == false) {
        throw ApiFailure(
          data['error']?['message']?.toString() ?? 'Yêu cầu không thành công.',
        );
      }
      return data is Map && data.containsKey('result') ? data['result'] : data;
    } on DioException catch (e) {
      await _handleDio(e);
    }
  }

  Future<Never> _handleDio(DioException e) async {
    if (e.type == DioExceptionType.connectionTimeout ||
        e.type == DioExceptionType.receiveTimeout ||
        e.type == DioExceptionType.sendTimeout) {
      throw ApiFailure(
        'Kết nối máy chủ quá thời gian. Kiểm tra mạng và thử lại.',
      );
    }
    if (e.type == DioExceptionType.connectionError ||
        e.type == DioExceptionType.badCertificate) {
      throw ApiFailure(
        'Không kết nối được máy chủ. Kiểm tra API_BASE_URL, HTTPS và cấu hình CORS.',
      );
    }
    if (e.response?.statusCode == 401) {
      final prefs = await SharedPreferences.getInstance();
      await prefs.remove('student.accessToken');
      throw ApiFailure('Phiên đăng nhập hết hạn. Hãy đăng nhập lại.');
    }
    if (e.response?.statusCode == 404) {
      throw ApiFailure('Backend chưa cung cấp endpoint này.');
    }
    throw ApiFailure('Lỗi máy chủ (${e.response?.statusCode ?? 'mạng'}).');
  }

  Future<void> login(String password) async {
    final result = await _map(
      dio.post(
        '/api/TokenAuth/Authenticate',
        data: {'userNameOrEmailAddress': '2380600375', 'password': password},
      ),
    );
    final token = result['accessToken']?.toString();
    if (token == null || token.isEmpty) {
      throw ApiFailure('Backend không trả về access token.');
    }
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString('student.accessToken', token);
    await prefs.setString('student.code', '2380600375');
  }

  Future<List<ExamItem>> listExams() async {
    final raw = await _data(
      dio.get('/api/exams', queryParameters: {'status': 'published'}),
    );
    final rows = raw is List
        ? raw
        : (raw is Map ? (raw['items'] ?? raw['exams']) : null);
    if (rows is! List) {
      throw ApiFailure(
        'Backend chưa trả danh sách Published theo hợp đồng API.',
      );
    }
    return rows
        .map((e) => ExamItem.fromJson(Map<String, dynamic>.from(e as Map)))
        .toList();
  }

  Future<ExamContent> content(String id) async =>
      ExamContent.fromJson(await _map(dio.get('/api/exams/$id/content')));
  Future<String> start(String id) async {
    final m = await _map(dio.post('/api/exams/$id/attempts'));
    return (m['attemptId'] ?? m['id']).toString();
  }

  Future<void> save(String id, int no, String? choice) async {
    await _data(
      dio.put('/api/attempts/$id/answers/$no', data: {'answerKey': choice}),
    );
  }

  Future<ExamResult> submit(
    String id,
    bool automatic,
    Map<int, String> answerSnapshot,
  ) async {
    final serializedAnswers = <String, String?>{
      for (final entry in answerSnapshot.entries)
        entry.key.toString(): entry.value.isEmpty ? null : entry.value,
    };
    final response = await _map(
      dio.post(
        '/api/attempts/$id/submit',
        data: {'autoSubmitted': automatic, 'answers': serializedAnswers},
      ),
    );
    return ExamResult.fromJson(response);
  }
}

class ExamItem {
  ExamItem({
    required this.id,
    required this.name,
    required this.code,
    required this.duration,
    required this.total,
    required this.active,
  });
  final String id, name, code;
  final int duration, total;
  final bool active;
  factory ExamItem.fromJson(Map<String, dynamic> j) => ExamItem(
        id: (j['id'] ?? j['Id']).toString(),
        name: (j['name'] ?? j['Name'] ?? 'TOEIC Reading').toString(),
        code: (j['code'] ?? j['Code'] ?? '').toString(),
        duration: (j['durationMinutes'] ?? j['DurationMinutes'] ?? 75) as int,
        total: (j['totalQuestions'] ?? j['TotalQuestions'] ?? 100) as int,
        active: (j['active'] ?? j['Active'] ?? true) == true,
      );
}

class Choice {
  Choice(this.key, this.text);
  final String key, text;
}

class ExamQuestion {
  ExamQuestion(
    this.no,
    this.prompt,
    this.choices,
    this.answer,
    this.hint,
    this.passageId,
  );
  final int no;
  final String prompt, answer, hint;
  final List<Choice> choices;
  final String? passageId;
  factory ExamQuestion.fromJson(Map<String, dynamic> j) => ExamQuestion(
        (j['no'] ?? j['questionNo'] ?? j['QuestionNo']) as int,
        (j['prompt'] ?? j['content'] ?? j['Content'] ?? '').toString(),
        ((j['choices'] ?? j['answers'] ?? j['Answers'] ?? []) as List)
            .map(
              (x) => Choice(
                (x['key'] ?? x['answerKey'] ?? '').toString(),
                (x['text'] ?? x['content'] ?? '').toString(),
              ),
            )
            .toList(),
        (j['answer'] ?? j['correctAnswer'] ?? '').toString(),
        (j['hint'] ?? j['explanation'] ?? '').toString(),
        j['passageId']?.toString(),
      );
}

class Passage {
  Passage(this.id, this.title, this.eyebrow, this.body);
  final String id, title, eyebrow, body;
  factory Passage.fromJson(Map<String, dynamic> j) => Passage(
        (j['id'] ?? '').toString(),
        (j['title'] ?? '').toString(),
        (j['eyebrow'] ?? j['title'] ?? '').toString(),
        (j['body'] ?? j['content'] ?? '').toString(),
      );
}

class ExamContent {
  ExamContent(this.questions, this.passages);
  final List<ExamQuestion> questions;
  final List<Passage> passages;
  factory ExamContent.fromJson(Map<String, dynamic> j) => ExamContent(
        ((j['questions'] ?? j['Questions'] ?? []) as List)
            .map((x) =>
                ExamQuestion.fromJson(Map<String, dynamic>.from(x as Map)))
            .toList(),
        ((j['passages'] ?? j['Passages'] ?? []) as List)
            .map((x) => Passage.fromJson(Map<String, dynamic>.from(x as Map)))
            .toList(),
      );
}

class ExamResult {
  ExamResult(
    this.correct,
    this.wrong,
    this.skipped,
    this.answers,
    this.correctAnswers,
    this.autoSubmitted,
  );
  final int correct, wrong, skipped;
  final Map<int, String> answers;
  final Map<int, String> correctAnswers;
  final bool autoSubmitted;
  factory ExamResult.fromJson(Map<String, dynamic> j) {
    final raw = j['answers'] ?? j['Answers'] ?? {};
    final correct = j['correctAnswers'] ?? j['CorrectAnswers'] ?? {};
    return ExamResult(
      (j['correct'] ?? j['correctCount'] ?? 0) as int,
      (j['wrong'] ?? j['wrongCount'] ?? 0) as int,
      (j['skipped'] ?? j['skippedCount'] ?? 0) as int,
      raw is Map
          ? raw.map((k, v) => MapEntry(int.parse(k.toString()), v.toString()))
          : {},
      correct is Map
          ? correct
              .map((k, v) => MapEntry(int.parse(k.toString()), v.toString()))
          : {},
      j['autoSubmitted'] == true,
    );
  }
}
