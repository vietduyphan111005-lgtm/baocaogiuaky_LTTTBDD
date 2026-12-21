// ignore_for_file: deprecated_member_use
import 'dart:async';
import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'api.dart';

const ink = Color(0xff17223e);
const violet = Color(0xff4438d2);
const pageBg = Color(0xfff4f6fb);
const stroke = Color(0xffdce3ef);
const secondary = Color(0xff52627f);

class ReadlineStudentApp extends StatelessWidget {
  const ReadlineStudentApp({super.key});
  @override
  Widget build(BuildContext context) => MaterialApp(
        title: 'Readline Student',
        debugShowCheckedModeBanner: false,
        theme: ThemeData(
          useMaterial3: true,
          brightness: Brightness.light,
          scaffoldBackgroundColor: pageBg,
          colorScheme: ColorScheme.fromSeed(
            seedColor: violet,
            brightness: Brightness.light,
          ),
          appBarTheme: const AppBarTheme(
            backgroundColor: Colors.white,
            foregroundColor: ink,
            elevation: 0,
          ),
          cardTheme: CardThemeData(
            color: Colors.white,
            elevation: 0,
            shape: RoundedRectangleBorder(
              borderRadius: BorderRadius.circular(16),
              side: const BorderSide(color: stroke),
            ),
          ),
        ),
        home: StudentShell(api: StudentApi()),
      );
}

class StudentShell extends StatefulWidget {
  const StudentShell({super.key, required this.api});
  final StudentApi api;
  @override
  State<StudentShell> createState() => _StudentShellState();
}

class _StudentShellState extends State<StudentShell> {
  String page = 'list', error = '', attemptId = '';
  bool busy = false;
  List<ExamItem> exams = [];
  ExamItem? exam;
  ExamContent? content;
  ExamResult? result;

  @override
  void initState() {
    super.initState();
    _loadExams();
  }

  Future<void> _loadExams() async {
    setState(() {
      busy = true;
      error = '';
    });
    try {
      exams = await widget.api.listExams();
    } catch (e) {
      error = e.toString();
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> _start(ExamItem selected) async {
    setState(() {
      busy = true;
      error = '';
    });
    try {
      final values = await Future.wait([
        widget.api.content(selected.id),
        widget.api.start(selected.id),
      ]);
      exam = selected;
      content = values[0] as ExamContent;
      attemptId = values[1] as String;
      result = null;
      page = 'exam';
    } catch (e) {
      error = e.toString();
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> _submit(bool automatic, Map<int, String> answerSnapshot) async {
    if (exam == null) return;
    setState(() {
      busy = true;
      error = '';
    });
    try {
      result = await widget.api.submit(attemptId, automatic, answerSnapshot);
      final prefs = await SharedPreferences.getInstance();
      await prefs.remove('student.attempt.$attemptId.answers');
      page = 'result';
    } catch (e) {
      error = e.toString();
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    if (page == 'exam' && exam != null && content != null) {
      return ExamPage(
        key: ValueKey(attemptId),
        api: widget.api,
        exam: exam!,
        content: content!,
        attemptId: attemptId,
        onSubmit: _submit,
        onExit: () => setState(() => page = 'list'),
      );
    }
    if (page == 'result' && exam != null && content != null && result != null) {
      return ResultPage(
        exam: exam!,
        content: content!,
        result: result!,
        onBack: () => setState(() => page = 'list'),
      );
    }
    return _listPage();
  }

  Widget _listPage() => Scaffold(
        appBar: AppBar(
          title: const Brand(compact: true),
        ),
        body: RefreshIndicator(
          onRefresh: _loadExams,
          child: ListView(
            padding: const EdgeInsets.fromLTRB(16, 8, 16, 24),
            children: [
              hero(
                'READLINE / PRACTICE',
                'TOEIC Reading',
                'Luyện đọc theo cấu trúc bài thi TOEIC.',
              ),
              const SizedBox(height: 20),
              Row(
                children: [
                  const Expanded(
                    child: Text(
                      'Đề đã xuất bản',
                      style: TextStyle(
                        fontSize: 24,
                        fontWeight: FontWeight.w800,
                        color: ink,
                      ),
                    ),
                  ),
                  badge(
                    '${exams.where((e) => e.active).length.toString().padLeft(2, '0')} đề đang mở',
                  ),
                ],
              ),
              const SizedBox(height: 12),
              if (busy && exams.isNotEmpty)
                const Padding(
                  padding: EdgeInsets.only(bottom: 10),
                  child: LinearProgressIndicator(color: violet),
                ),
              if (error.isNotEmpty) notice(error, danger: true),
              if (busy && exams.isEmpty)
                const Padding(
                  padding: EdgeInsets.all(32),
                  child: Center(child: CircularProgressIndicator()),
                ),
              if (!busy && error.isEmpty && exams.isEmpty)
                panel(const Text('Chưa có đề Published từ máy chủ.')),
              ...exams.map(
                (item) => Card(
                  child: Padding(
                    padding: const EdgeInsets.all(16),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        Row(
                          children: [
                            Expanded(
                              child: Text(
                                item.name,
                                style: const TextStyle(
                                  fontSize: 20,
                                  fontWeight: FontWeight.w800,
                                  color: ink,
                                ),
                              ),
                            ),
                            badge(
                              item.active ? 'Đang mở' : 'Ca thi đã đóng',
                              good: item.active,
                            ),
                          ],
                        ),
                        const SizedBox(height: 10),
                        Text(
                          '${item.duration} phút · ${item.total} câu · ${item.code}',
                          style: const TextStyle(color: secondary),
                        ),
                        const SizedBox(height: 12),
                        FilledButton(
                          onPressed:
                              item.active && !busy ? () => _start(item) : null,
                          style: primaryButton(),
                          child: Text(
                            item.active ? 'Bắt đầu  →' : 'Chưa thể bắt đầu',
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
              ),
              panel(
                const Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'Trước khi bắt đầu',
                      style: TextStyle(
                        fontWeight: FontWeight.w800,
                        fontSize: 18,
                        color: ink,
                      ),
                    ),
                    SizedBox(height: 6),
                    Text(
                      'Đồng hồ chạy ngay khi bạn bắt đầu. Hết giờ, hệ thống tự nộp bài.',
                      style: TextStyle(color: secondary),
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
      );
}

class ExamPage extends StatefulWidget {
  const ExamPage({
    super.key,
    required this.api,
    required this.exam,
    required this.content,
    required this.attemptId,
    required this.onSubmit,
    required this.onExit,
  });
  final StudentApi api;
  final ExamItem exam;
  final ExamContent content;
  final String attemptId;
  final Future<void> Function(bool, Map<int, String>) onSubmit;
  final VoidCallback onExit;
  @override
  State<ExamPage> createState() => _ExamPageState();
}

class _ExamPageState extends State<ExamPage> {
  late int seconds;
  int current = 101;
  bool mapVisible = false, locked = false, saving = false;
  String saveError = '';
  final Map<int, String> answers = {};
  final Set<int> marked = {};
  Timer? timer;
  @override
  void initState() {
    super.initState();
    seconds = widget.exam.duration * 60;
    _restoreAnswers();
    timer = Timer.periodic(const Duration(seconds: 1), (t) {
      if (seconds <= 1) {
        t.cancel();
        setState(() {
          seconds = 0;
          locked = true;
        });
        widget.onSubmit(true, Map<int, String>.from(answers));
      } else {
        setState(() => seconds--);
      }
    });
  }

  Future<void> _restoreAnswers() async {
    final prefs = await SharedPreferences.getInstance();
    final raw = prefs.getString('student.attempt.${widget.attemptId}.answers');
    if (raw == null || !mounted) return;
    try {
      final saved = Map<String, dynamic>.from(jsonDecode(raw) as Map);
      setState(() {
        for (final entry in saved.entries) {
          answers[int.parse(entry.key)] = entry.value.toString();
        }
      });
    } catch (_) {
      await prefs.remove('student.attempt.${widget.attemptId}.answers');
    }
  }

  @override
  void dispose() {
    timer?.cancel();
    super.dispose();
  }

  ExamQuestion? get question {
    for (final q in widget.content.questions) {
      if (q.no == current) return q;
    }
    return null;
  }

  Passage? get passage {
    final id = question?.passageId;
    if (id == null) return null;
    for (final p in widget.content.passages) {
      if (p.id == id) return p;
    }
    return null;
  }

  int get part => current < 131
      ? 5
      : current < 147
          ? 6
          : 7;
  Future<void> choose(String key) async {
    if (locked || question == null) return;
    setState(() {
      answers[current] = answers[current] == key ? '' : key;
      saving = true;
    });
    final prefs = await SharedPreferences.getInstance();
    final localSnapshot = <String, String>{
      for (final entry in answers.entries) entry.key.toString(): entry.value,
    };
    await prefs.setString(
      'student.attempt.${widget.attemptId}.answers',
      jsonEncode(localSnapshot),
    );
    final value = answers[current]!.isEmpty ? null : answers[current];
    try {
      await widget.api.save(widget.attemptId, current, value);
      saveError = '';
    } catch (e) {
      saveError = e.toString();
    } finally {
      if (mounted) setState(() => saving = false);
    }
  }

  void confirmSubmit() {
    final remaining =
        widget.exam.total - answers.values.where((v) => v.isNotEmpty).length;
    showDialog<void>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Nộp bài ngay?'),
        content: Text(
          'Bạn đã trả lời ${widget.exam.total - remaining}/${widget.exam.total} câu. Sau khi nộp, bạn không thể thay đổi đáp án.\n\n$remaining câu chưa làm sẽ được tính là bỏ qua.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialogContext),
            child: const Text('Làm tiếp'),
          ),
          FilledButton(
            onPressed: () {
              Navigator.pop(dialogContext);
              timer?.cancel();
              widget.onSubmit(false, Map<int, String>.from(answers));
            },
            child: const Text('Xác nhận nộp'),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final clock =
        '${(seconds ~/ 60).toString().padLeft(2, '0')}:${(seconds % 60).toString().padLeft(2, '0')}';
    return Scaffold(
      appBar: AppBar(
        leading: IconButton(
          onPressed: widget.onExit,
          icon: const Icon(Icons.arrow_back),
        ),
        title: Text(
          mapVisible ? 'Bản đồ câu hỏi' : widget.exam.name,
          style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700),
        ),
        actions: [
          badge(clock, danger: seconds <= 300),
          const SizedBox(width: 12),
        ],
      ),
      bottomNavigationBar: SafeArea(
        child: Padding(
          padding: const EdgeInsets.all(12),
          child: Row(
            children: [
              Expanded(
                child: OutlinedButton(
                  onPressed: () => setState(() => mapVisible = !mapVisible),
                  style: outlineButton(),
                  child: Text(mapVisible ? 'Về làm bài' : 'Bản đồ 100 câu'),
                ),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: FilledButton(
                  onPressed: mapVisible
                      ? confirmSubmit
                      : () => setState(
                            () =>
                                current = current < 200 ? current + 1 : current,
                          ),
                  style: primaryButton(),
                  child: Text(mapVisible ? 'Nộp bài' : 'Câu tiếp  →'),
                ),
              ),
            ],
          ),
        ),
      ),
      body: mapVisible ? _questionMap() : _questionBody(clock),
    );
  }

  Widget _questionMap() {
    final answered = answers.values.where((v) => v.isNotEmpty).length;
    return Column(
      children: [
        Padding(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                '$answered / ${widget.exam.total} đã trả lời',
                style: const TextStyle(
                  fontWeight: FontWeight.w800,
                  fontSize: 25,
                ),
              ),
              const Text(
                'Chạm một ô để đến câu hỏi tương ứng.',
                style: TextStyle(color: secondary),
              ),
            ],
          ),
        ),
        Expanded(
          child: GridView.builder(
            padding: const EdgeInsets.symmetric(horizontal: 14),
            gridDelegate: const SliverGridDelegateWithFixedCrossAxisCount(
              crossAxisCount: 8,
              mainAxisSpacing: 4,
              crossAxisSpacing: 4,
            ),
            itemCount: widget.exam.total,
            itemBuilder: (context, index) {
              final number = index + 101;
              final done = (answers[number] ?? '').isNotEmpty;
              final isMarked = marked.contains(number);
              return OutlinedButton(
                onPressed: () => setState(() {
                  current = number;
                  mapVisible = false;
                }),
                style: OutlinedButton.styleFrom(
                  padding: EdgeInsets.zero,
                  backgroundColor: isMarked
                      ? const Color(0xffffefd2)
                      : done
                          ? const Color(0xffeeedff)
                          : Colors.white,
                  side: const BorderSide(color: stroke),
                ),
                child: Text(
                  '$number',
                  style: TextStyle(
                    fontSize: 12,
                    fontWeight: FontWeight.w700,
                    color: done ? violet : secondary,
                  ),
                ),
              );
            },
          ),
        ),
      ],
    );
  }

  Widget _questionBody(String clock) => ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Row(
            children: [
              badge(
                'PART $part / ${part == 5 ? 'HOÀN THÀNH CÂU' : part == 6 ? 'ĐIỀN VÀO CHỖ TRỐNG' : 'ĐỌC HIỂU'}',
              ),
              const Spacer(),
              badge(
                locked
                    ? 'Đã khóa'
                    : saving
                        ? 'Đang lưu…'
                        : 'Đã lưu tạm',
                good: !locked,
              ),
            ],
          ),
          if (seconds <= 300 && !locked)
            notice(
              'Sắp hết giờ. Hãy kiểm tra các câu chưa làm trước khi nộp.',
              warn: true,
            ),
          if (locked)
            notice(
              'Hết giờ · Đã tự thu bài. Đáp án đã lưu được nộp và bị khóa.',
              danger: true,
            ),
          if (passage != null)
            panel(
              Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    passage!.eyebrow.toUpperCase(),
                    style: const TextStyle(
                      color: violet,
                      fontWeight: FontWeight.w800,
                    ),
                  ),
                  Text(
                    passage!.title,
                    style: const TextStyle(
                      fontSize: 20,
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                  Text(passage!.body),
                ],
              ),
            ),
          panel(
            question == null
                ? Text('Câu $current chưa có dữ liệu từ máy chủ.')
                : _questionCard(question!),
          ),
          if (saveError.isNotEmpty) notice(saveError, danger: true),
        ],
      );
  Widget _questionCard(ExamQuestion q) => Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              Expanded(
                child: Text(
                  'Câu ${q.no}',
                  style: const TextStyle(
                      fontSize: 26, fontWeight: FontWeight.w800),
                ),
              ),
              TextButton(
                onPressed: locked
                    ? null
                    : () => setState(() {
                          marked.contains(current)
                              ? marked.remove(current)
                              : marked.add(current);
                        }),
                child: Text(
                  marked.contains(current) ? '★ Đã đánh dấu' : '☆ Đánh dấu',
                ),
              ),
            ],
          ),
          Text(
            q.prompt,
            style: const TextStyle(fontSize: 20, fontWeight: FontWeight.w600),
          ),
          const SizedBox(height: 12),
          ...q.choices.map((choice) {
            final selected = answers[current] == choice.key;
            return Padding(
              padding: const EdgeInsets.only(bottom: 8),
              child: OutlinedButton(
                onPressed: locked ? null : () => choose(choice.key),
                style: OutlinedButton.styleFrom(
                  alignment: Alignment.centerLeft,
                  padding: const EdgeInsets.all(14),
                  backgroundColor:
                      selected ? const Color(0xffeeedff) : Colors.white,
                  side: BorderSide(
                    color: selected ? violet : stroke,
                    width: selected ? 1.5 : 1,
                  ),
                ),
                child: Row(
                  children: [
                    CircleAvatar(
                      radius: 15,
                      backgroundColor: selected ? violet : pageBg,
                      foregroundColor: selected ? Colors.white : secondary,
                      child: Text(choice.key),
                    ),
                    const SizedBox(width: 12),
                    Expanded(
                      child: Text(
                        choice.text,
                        style: const TextStyle(fontSize: 17, color: ink),
                      ),
                    ),
                    if (selected)
                      const Text(
                        '✓ Đã chọn',
                        style: TextStyle(
                          color: violet,
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                  ],
                ),
              ),
            );
          }),
          if (!locked && (answers[current] ?? '').isNotEmpty)
            TextButton(
              onPressed: () => choose(answers[current]!),
              child: const Text('Bỏ chọn đáp án · Chạm đáp án khác để đổi'),
            ),
        ],
      );
}

class ResultPage extends StatelessWidget {
  const ResultPage({
    super.key,
    required this.exam,
    required this.content,
    required this.result,
    required this.onBack,
  });
  final ExamItem exam;
  final ExamContent content;
  final ExamResult result;
  final VoidCallback onBack;
  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(
          leading: IconButton(
            onPressed: onBack,
            icon: const Icon(Icons.arrow_back),
          ),
          title: const Text('Kết quả'),
        ),
        bottomNavigationBar: SafeArea(
          child: Padding(
            padding: const EdgeInsets.all(12),
            child: FilledButton(
              onPressed: onBack,
              style: primaryButton(),
              child: const Text('Về đề thi'),
            ),
          ),
        ),
        body: ListView(
          padding: const EdgeInsets.all(16),
          children: [
            hero(
              exam.name,
              result.autoSubmitted ? 'TỰ NỘP · HẾT GIỜ' : 'ĐÃ NỘP',
              '${result.correct} / ${exam.total} câu đúng',
            ),
            Row(
              children: [
                metric('${result.correct}', 'Đúng', const Color(0xff14745d)),
                metric('${result.wrong}', 'Sai', const Color(0xffbe2442)),
                metric('${result.skipped}', 'Bỏ qua', secondary),
              ],
            ),
            panel(
              Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const Text(
                    'Tóm tắt từng Part',
                    style: TextStyle(fontSize: 21, fontWeight: FontWeight.w800),
                  ),
                  for (final partNo in [5, 6, 7]) _partSummary(partNo),
                ],
              ),
            ),
            panel(
              const Text(
                'Ôn lại câu sai và câu bỏ qua\nMở bài làm để so sánh đáp án và đọc gợi ý.',
                style: TextStyle(color: secondary),
              ),
            ),
            ...content.questions
                .where((q) =>
                    result.answers[q.no] !=
                    (result.correctAnswers[q.no] ?? q.answer))
                .map(
                  (q) => panel(
                    Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          'Câu ${q.no} · ${(result.answers[q.no] ?? '').isEmpty ? 'Bỏ qua' : 'Trả lời sai'}',
                          style: const TextStyle(fontWeight: FontWeight.w800),
                        ),
                        Text(q.prompt),
                        for (final choice in q.choices)
                          Text(
                            '${choice.key}. ${choice.text}${choice.key == (result.correctAnswers[q.no] ?? q.answer) ? '  ✓ Đáp án đúng' : ''}${choice.key == result.answers[q.no] ? '  · Bạn chọn' : ''}',
                          ),
                        if (q.hint.isNotEmpty)
                          notice('Gợi ý: ${q.hint}', warn: true),
                      ],
                    ),
                  ),
                ),
          ],
        ),
      );
  Widget _partSummary(int p) {
    final start = p == 5
        ? 101
        : p == 6
            ? 131
            : 147;
    final end = p == 5
        ? 130
        : p == 6
            ? 146
            : 200;
    final questions = content.questions.where(
      (q) => q.no >= start && q.no <= end,
    );
    final correct = questions
        .where((q) =>
            result.answers[q.no] == (result.correctAnswers[q.no] ?? q.answer))
        .length;
    final answered =
        questions.where((q) => (result.answers[q.no] ?? '').isNotEmpty).length;
    return ListTile(
      contentPadding: EdgeInsets.zero,
      title: Text('Part $p'),
      trailing: Text(
        '$correct đúng · ${answered - correct} sai · ${questions.length - answered} bỏ qua',
        style: const TextStyle(color: secondary),
      ),
    );
  }
}

class Brand extends StatelessWidget {
  const Brand({super.key, this.compact = false});
  final bool compact;
  @override
  Widget build(BuildContext context) => Row(
        children: [
          Container(
            width: compact ? 36 : 48,
            height: compact ? 36 : 48,
            alignment: Alignment.center,
            decoration: BoxDecoration(
              color: violet,
              borderRadius: BorderRadius.circular(12),
            ),
            child: Text(
              'R',
              style: TextStyle(
                color: Colors.white,
                fontSize: compact ? 22 : 28,
                fontWeight: FontWeight.w800,
              ),
            ),
          ),
          const SizedBox(width: 10),
          Text(
            'Readline',
            style: TextStyle(
              fontWeight: FontWeight.w800,
              fontSize: compact ? 20 : 27,
              color: ink,
            ),
          ),
        ],
      );
}

Widget hero(String eyebrow, String title, String subtitle) => Container(
      padding: const EdgeInsets.all(22),
      decoration: BoxDecoration(
        color: ink,
        borderRadius: BorderRadius.circular(22),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          badge(eyebrow, dark: true),
          const SizedBox(height: 14),
          Text(
            title,
            style: const TextStyle(
              color: Colors.white,
              fontSize: 30,
              fontWeight: FontWeight.w800,
            ),
          ),
          Text(
            subtitle,
            style: const TextStyle(color: Color(0xffcbd4e8), fontSize: 16),
          ),
          const SizedBox(height: 12),
          const Text(
            'Part 5     Part 6     Part 7',
            style: TextStyle(color: Colors.white, fontWeight: FontWeight.w700),
          ),
        ],
      ),
    );
Widget panel(Widget child) => Card(
      child: Padding(padding: const EdgeInsets.all(16), child: child),
    );
Widget badge(
  String text, {
  bool good = false,
  bool danger = false,
  bool warn = false,
  bool dark = false,
}) =>
    Container(
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 7),
      decoration: BoxDecoration(
        color: dark
            ? const Color(0xff2d385c)
            : good
                ? const Color(0xffe3f6ef)
                : danger
                    ? const Color(0xffffedf0)
                    : warn
                        ? const Color(0xfffff0d4)
                        : const Color(0xffeeedff),
        borderRadius: BorderRadius.circular(12),
      ),
      child: Text(
        text,
        style: TextStyle(
          color: dark
              ? Colors.white
              : good
                  ? const Color(0xff14745d)
                  : danger
                      ? const Color(0xffbd2441)
                      : warn
                          ? const Color(0xff915000)
                          : violet,
          fontWeight: FontWeight.w700,
        ),
      ),
    );
Widget notice(String text, {bool danger = false, bool warn = false}) =>
    Container(
      margin: const EdgeInsets.symmetric(vertical: 6),
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: danger ? const Color(0xffffedf0) : const Color(0xfffff0d4),
        borderRadius: BorderRadius.circular(14),
      ),
      child: Text(
        text,
        style: TextStyle(
          color: danger ? const Color(0xffbd2441) : const Color(0xff915000),
          fontWeight: FontWeight.w600,
        ),
      ),
    );
Widget metric(String value, String label, Color color) => Expanded(
      child: Padding(
        padding: const EdgeInsets.only(right: 6),
        child: panel(
          Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                value,
                style: TextStyle(
                  fontSize: 25,
                  fontWeight: FontWeight.w800,
                  color: color,
                ),
              ),
              Text(label, style: const TextStyle(color: secondary)),
            ],
          ),
        ),
      ),
    );
ButtonStyle primaryButton() => FilledButton.styleFrom(
      backgroundColor: violet,
      foregroundColor: Colors.white,
      minimumSize: const Size.fromHeight(52),
      textStyle: const TextStyle(fontSize: 17, fontWeight: FontWeight.w700),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
    );
ButtonStyle outlineButton() => OutlinedButton.styleFrom(
      foregroundColor: ink,
      minimumSize: const Size.fromHeight(52),
      textStyle: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
      side: const BorderSide(color: stroke),
    );
