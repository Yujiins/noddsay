"""motion_improve.py 검사(표준 라이브러리 unittest). Unity 없이 합성 replay.json으로 후보 만들기 · 채택 규칙 · 승인 파일 · MoveRules 고치기를 본다.

  python -I -X utf8 scripts/motion-improve/test_motion_improve.py
"""
import importlib.util
import json
import os
import tempfile
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
spec = importlib.util.spec_from_file_location('motion_improve', HERE / 'motion_improve.py')
mi = importlib.util.module_from_spec(spec)
spec.loader.exec_module(mi)

OPT = {'minNear': 3, 'maxRelax': 0.3, 'steps': [1 / 3, 2 / 3, 1.0], 'condsPerMotion': 2, 'maxCandidates': 12, 'excludeConds': ['BowHip']}
GATE = {'minGainPp': 5.0, 'minTargetRequests': 10, 'holdoutMinGainPp': 0.0, 'offTolerancePerMin': 0.0, 'rowForwardDropPct': 1.0}


def motion(codes, hit, n, solo=True):
    return {'id': codes + (':solo' if solo else ':team'), 'codes': codes, 'solo': solo, 'label': codes, 'hit': hit, 'n': n}


def block(date, motions, off=1.0, croc_off=0.5, fwd=100.0, flips=0, minutes=10.0):
    return {'date': date, 'games': 1, 'minutes': minutes, 'motions': motions, 'offSec': {'Croc': croc_off, 'Bow': off - croc_off},
            'offSecTotal': off, 'forwardSec': fwd, 'backwardSec': 0.0, 'rowFlips': flips}


def entry(name, by_date, is_base=False, gained=0, lost=0):
    return {'name': name, 'isBase': is_base, 'diff': '' if is_base else name, 'changes': {}, 'gained': gained, 'lost': lost, 'byDate': by_date}


def near(date, cond, value, threshold, above, codes='CrocClap'):
    slack = value - threshold if above else threshold - value
    return {'game': 'g', 'date': date, 'request': 1, 'motion': codes + ':solo', 'codes': codes, 'slot': 1, 'share': 0.1,
            'cond': cond, 'value': value, 'threshold': threshold, 'above': above, 'slack': slack}


def base_replay():
    days = ['2026-11-11', '2026-11-12', '2026-11-13']
    by = [block(days[0], [motion('CrocClap', 20, 40), motion('Bow', 30, 30)]),
          block(days[1], [motion('CrocClap', 10, 15), motion('Bow', 20, 20)]),
          block(days[2], [motion('CrocClap', 9, 9), motion('Bow', 10, 10)])]
    nm = [near(days[0], 'CrocDx', v, 0.5, False) for v in (0.52, 0.55, 0.58, 0.61, 0.9)]
    nm += [near(days[1], 'CrocDx', 0.53, 0.5, False)]                         # 검증 날짜: 후보 만들 때 안 씀
    nm += [near(days[0], 'BowHip', -0.3, -0.25, True, codes='Bow')] * 4        # 빼는 조건
    nm += [near(days[0], 'CrocDx', 0.3, 0.5, False)]                          # 여유가 +(통과한 조건) → 무시
    return {'dates': days, 'thresholds': {'CrocDx': 0.5, 'BowHip': -0.25, 'PeekAbove': 0.3, 'BowTorso': 1.0},
            'candidates': [entry('지금 기준', by, is_base=True)], 'nearMisses': nm, 'judgeVersion': 'test'}


class SplitTests(unittest.TestCase):
    def test_holdout_walks_back_until_enough_misses(self):
        days = ['a', 'b', 'c']
        self.assertEqual(mi.split_dates(days, {'a': 20, 'b': 5, 'c': 0}, 3), (['a'], ['b', 'c']))
        self.assertEqual(mi.split_dates(days, {'a': 20, 'b': 0, 'c': 4}, 3), (['a', 'b'], ['c']))

    def test_no_holdout_when_misses_only_in_first_date(self):
        self.assertEqual(mi.split_dates(['a', 'b'], {'a': 9, 'b': 0}, 3), (['a', 'b'], []))
        self.assertEqual(mi.split_dates(['a'], {'a': 9}, 3), (['a'], []))


class NeededValueTests(unittest.TestCase):
    def test_below_threshold_rounds_up_past_value(self):
        self.assertEqual(mi.needed_value(near('d', 'CrocDx', 0.581, 0.5, False), 0.5), 0.59)
        self.assertEqual(mi.needed_value(near('d', 'CrocDx', 0.6, 0.5, False), 0.5), 0.61)  # 같으면 통과 못 하니 한 칸 더

    def test_above_threshold_rounds_down_past_value(self):
        self.assertEqual(mi.needed_value(near('d', 'BowNose', -0.334, -0.3, True), -0.3), -0.34)

    def test_negated_and_fixed_thresholds(self):
        # PeekAbove: 근접 점수 기준은 -필드 값, 값이 -0.25면 필드는 0.25보다 커야(→ 0.26)
        self.assertEqual(mi.needed_value(near('d', 'PeekAbove', -0.255, -0.3, True), 0.3), 0.26)
        self.assertIsNone(mi.needed_value(near('d', 'PeekSpread', -0.1, 0.0, True), 0.4))


class ProposeTests(unittest.TestCase):
    def test_candidates_from_search_dates_only_and_excluded_conds(self):
        cands, notes, splits = mi.propose_candidates(base_replay(), {'candidates': []}, OPT, 3)
        self.assertEqual(splits['CrocClap'], {'search': ['2026-11-11'], 'holdout': ['2026-11-12', '2026-11-13']})
        self.assertEqual([c['id'] for c in cands], ['CrocDx=0.53', 'CrocDx=0.59', 'CrocDx=0.62'])
        self.assertTrue(all(c['holdout'] == ['2026-11-12', '2026-11-13'] for c in cands))
        self.assertEqual([c['covers'] for c in cands], [1, 3, 4])
        self.assertTrue(any('BowHip' in n and 'excludeConds' in n for n in notes))
        self.assertFalse(any(c['cond'] == 'BowHip' for c in cands))

    def test_rejected_value_and_further_are_not_proposed_again(self):
        approvals = {'candidates': [{'id': 'CrocDx=0.59', 'status': 'rejected', 'reason': '박수 오인식', 'changes': {'CrocDx': 0.59}, 'current': {'CrocDx': 0.5}}]}
        cands, notes, _ = mi.propose_candidates(base_replay(), approvals, OPT, 3)
        self.assertEqual([c['id'] for c in cands], ['CrocDx=0.53'])
        self.assertEqual(sum('거절된 CrocDx=0.59' in n for n in notes), 2)

    def test_too_few_near_misses_in_range(self):
        cands, notes, _ = mi.propose_candidates(base_replay(), {'candidates': []}, dict(OPT, minNear=5), 3)
        self.assertEqual(cands, [])
        self.assertTrue(any('범위' in n and 'CrocDx' in n for n in notes))


class GateTests(unittest.TestCase):
    META = {'id': 'CrocDx=0.6', 'target': 'CrocClap', 'cond': 'CrocDx', 'from': 0.5, 'to': 0.6}

    def run_gate(self, croc, other_bow=30, off=1.0, croc_off=0.5, flips=0, hold_croc=(12, 15)):
        base = base_replay()['candidates'][0]
        cand = entry('CrocDx=0.6', [block('2026-11-11', [motion('CrocClap', *croc), motion('Bow', other_bow, 30)], off=off, croc_off=croc_off, flips=flips),
                                     block('2026-11-12', [motion('CrocClap', *hold_croc), motion('Bow', 20, 20)]),
                                     block('2026-11-13', [motion('CrocClap', 9, 9), motion('Bow', 10, 10)])], gained=5)
        return mi.judge_candidate(base, cand, self.META, ['2026-11-11'], ['2026-11-12', '2026-11-13'], GATE)

    def test_passes_when_every_rule_holds(self):
        r = self.run_gate((23, 40))
        self.assertTrue(r['pass'], mi.rules_list(r))
        self.assertAlmostEqual(r['search']['gainPp'], 7.5)

    def test_each_rule_can_fail(self):
        fails = lambda r: {x['key'] for x in r['rules'] if not x['ok']}
        self.assertEqual(fails(self.run_gate((21, 40))), {'searchGain'})                      # +2.5%p
        self.assertEqual(fails(self.run_gate((23, 40), other_bow=29)), {'othersNoDrop'})     # 숙이기 하나 놓침
        self.assertEqual(fails(self.run_gate((23, 40), off=1.5, croc_off=1.0)), {'offNoIncrease'})
        self.assertEqual(fails(self.run_gate((23, 40), hold_croc=(10, 15))), {'holdoutGain'})
        self.assertEqual(fails(self.run_gate((23, 40), flips=2)), {'rowing'})

    def test_table_has_before_after_rows(self):
        table = mi.before_after_table(self.run_gate((23, 40)))
        self.assertIn('악어박수 성공률 — 탐색 날짜(11-11) | 50.0% (20/40) | 57.5% (23/40) | +7.5%p', table)
        self.assertIn('악어박수만', table)


class MoveRulesEditTests(unittest.TestCase):
    TEXT = (mi.ROOT / mi.MOVE_RULES).read_bytes().decode('utf-8')

    def test_changes_only_the_named_constant(self):
        cur = float(__import__('re').search(r'\bCrocDx = (-?[\d.]+)', self.TEXT).group(1))
        out = mi.set_const(self.TEXT, 'CrocDx', cur, 0.61)
        self.assertIn('CrocDx = 0.61,', out)
        self.assertEqual(len(out.splitlines()), len(self.TEXT.splitlines()))
        self.assertEqual([l for l in out.splitlines() if 'CrocDx' in l and l not in self.TEXT.splitlines()], [l for l in out.splitlines() if 'CrocDx = 0.61' in l])
        self.assertIn('public double CrocGap = MoveRules.CrocGap, CrocDx = MoveRules.CrocDx', out)  # MoveThresholds 필드는 그대로

    def test_refuses_when_current_value_moved(self):
        with self.assertRaises(ValueError):
            mi.set_const(self.TEXT, 'CrocDx', 0.123, 0.6)

    def test_constant_in_shared_declaration(self):
        cur = float(__import__('re').search(r'\bShare = (-?[\d.]+)', self.TEXT).group(1))
        self.assertIn('Share = 0.25,', mi.set_const(self.TEXT, 'Share', cur, 0.25))


class ApprovalTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        os.environ['MOTION_IMPROVE_HOME'] = self.tmp.name

    def tearDown(self):
        os.environ.pop('MOTION_IMPROVE_HOME', None)
        self.tmp.cleanup()

    def result(self, ok=True):
        r = GateTests().run_gate((23, 40) if ok else (20, 40))
        return r

    def test_pending_approve_reject_flow(self):
        run = Path(self.tmp.name) / 'runs' / 'r1'
        run.mkdir(parents=True)
        a = mi.load_approvals()
        self.assertEqual(mi.register_pending(a, [self.result(True)], run), ['CrocDx=0.6'])
        mi.save_approvals(a)
        saved = json.loads((Path(self.tmp.name) / 'approvals.json').read_text(encoding='utf-8'))
        self.assertEqual(saved['candidates'][0]['status'], 'pending')
        self.assertEqual(saved['candidates'][0]['changes'], {'CrocDx': 0.6})
        with self.assertRaises(SystemExit):
            mi.decide('CrocDx=0.6', 'rejected', reason='  ')  # 사유 없이는 거절 못 함
        c = mi.decide('CrocDx=0.6', 'rejected', reason='노 젓다 박수로 켜짐', by='tester')
        self.assertEqual((c['status'], c['decidedBy']), ('rejected', 'tester'))
        # 거절된 건 다음 실행에서 다시 대기로 올라가지 않는다
        a = mi.load_approvals()
        self.assertEqual(mi.register_pending(a, [self.result(True)], run), [])

    def test_failed_candidates_are_not_registered(self):
        a = mi.load_approvals()
        self.assertEqual(mi.register_pending(a, [self.result(False)], Path(self.tmp.name)), [])

    def test_mr_text_follows_convention_without_tool_credit(self):
        c = {'id': 'CrocDx=0.6', 'target': 'CrocClap', 'targetLabel': '악어박수', 'changes': {'CrocDx': 0.6}, 'current': {'CrocDx': 0.5},
             'decidedBy': 'tester', 'decidedAt': '2026-11-15T09:00:00+09:00'}
        commit, title, body = mi.mr_texts(c, 'auto/motion-croc-20261115', 'S15P31A206-999', self.result(True))
        self.assertEqual(commit, 'fix(motion): 악어박수 인식 기준 자동 조정 CrocDx 0.5 → 0.6 (S15P31A206-999)')
        self.assertTrue(title.startswith('[S15P31A206-999] fix: '))
        for head in ('## 관련 Jira 이슈', '## 병합 정보', '## 작업 내용', '## 테스트', '## 스크린샷 및 참고 사항', '## 배포 및 추가 반영'):
            self.assertIn(head, body)
        self.assertNotIn('Claude', body + commit + title)
        self.assertNotIn('Generated', body)


rspec = importlib.util.spec_from_file_location('rowing_forest', HERE / 'rowing_forest.py')
rf = importlib.util.module_from_spec(rspec)
rspec.loader.exec_module(rf)
LEGACY = mi.ROOT / 'Logs' / 'motion-improve' / 'rowing-legacy.json'


class ForestTests(unittest.TestCase):
    def test_rng_matches_js(self):
        r = rf.rng32(1)  # node: rng32(1) 앞 다섯 개(learn.mjs)
        self.assertEqual([r() for _ in range(5)], [0.6270739405881613, 0.002735721180215478, 0.5274470399599522, 0.9810509674716741, 0.9683778982143849])

    def test_numbers_print_like_json_stringify(self):
        vals = [0.25, 123.45, 1e-7, 0.000001, 1.5e20, 1e21, 3.0, -0.00012345, 0.1 + 0.2, 5e-324, 1 / 3]
        self.assertEqual([rf.js_num(v) for v in vals],
                         ['0.25', '123.45', '1e-7', '0.000001', '150000000000000000000', '1e+21', '3', '-0.00012345', '0.30000000000000004', '5e-324', '0.3333333333333333'])

    def test_small_forest_separates_and_predicts(self):
        xs = [[i / 10, (i % 3) / 3] for i in range(60)]
        ys = ['fwd' if x[0] < 3 else 'back' for x in xs]
        m = rf.round_like_train_model(rf.train_forest(xs, ys, trees=5, min_leaf=2))
        self.assertEqual(m['classes'], ['fwd', 'back'])
        self.assertGreater(rf.probs(m, [0.5, 0])[0], 0.7)
        self.assertGreater(rf.probs(m, [5.5, 0])[1], 0.7)

    @unittest.skipUnless(LEGACY.exists(), '기존 9명 견본(lab-rowing.mjs export-legacy)이 없음')
    def test_retrain_reproduces_game_model_exactly(self):
        legacy = json.loads(LEGACY.read_text(encoding='utf-8'))
        text = (mi.ROOT / mi.MODEL_PATH).read_text(encoding='utf-8')
        cols = json.loads(text)['model']['cols']
        m = rf.round_like_train_model(rf.train_forest([s['x'] for s in legacy['samples']], [s['y'] for s in legacy['samples']], cols=cols))
        self.assertEqual(rf.js_dumps(m), text[text.index('"model":') + 8:-1])


def tut_block(date, fwd=(4, 10.0, 9.0, 0.0), back=(4, 10.0, 3.0, 0.5), back_sec=0.0, fwd_sec=100.0, flips=0):
    def d(n, sec, correct, opposite):
        return {'n': n, 'sec': sec, 'correctSec': correct, 'oppositeSec': opposite, 'noneSec': sec - correct - opposite, 'lostSec': 0.0}
    return {'date': date, 'games': 1, 'minutes': 10.0, 'motions': [], 'offSec': {}, 'offSecTotal': 0.0, 'forwardSec': fwd_sec, 'backwardSec': back_sec,
            'rowFlips': flips, 'tutorial': {'Forward': d(*fwd), 'Backward': d(*back), 'skipped': 0}}


class RowingTests(unittest.TestCase):
    GATE = {'minGainPp': 2.0, 'maxDirDropPp': 1.0, 'maxOppositeIncreasePp': 0.0, 'legacyMaxDropPp': 1.0, 'raceBackwardTolerancePerMin': 0.0, 'rowForwardDropPct': 1.0}
    LEG = {'base': 93.0, 'cand': 93.2}

    def judge(self, hold_back=(4, 10.0, 4.0, 0.5), back_sec=0.0, legacy=None, hold_fwd=(4, 10.0, 9.0, 0.0)):
        base = {'byDate': [tut_block('a'), tut_block('b')]}
        cand = {'byDate': [tut_block('a'), tut_block('b', fwd=hold_fwd, back=hold_back, back_sec=back_sec)]}
        return mi.judge_rowing(base, cand, ['a'], ['b'], ['a', 'b'], legacy or self.LEG, self.GATE)

    def test_counts_and_split_by_instructions(self):
        e = {'byDate': [tut_block('a'), tut_block('b', fwd=(1, 1, 1, 0), back=(1, 1, 1, 0)), tut_block('c', fwd=(0, 0, 0, 0), back=(0, 0, 0, 0))]}
        counts = mi.instruction_counts(e)
        self.assertEqual(counts, {'a': 8, 'b': 2, 'c': 0})
        self.assertEqual(mi.split_dates(['a', 'b', 'c'], counts, 6), (['a', 'b', 'c'], []))   # 검증 날짜에 6개를 못 채움
        self.assertEqual(mi.split_dates(['a', 'b', 'c'], counts, 2), (['a'], ['b', 'c']))

    def test_rates_ignore_unseen_time(self):
        r = mi.tutorial_rates({'byDate': [tut_block('a', back=(4, 10.0, 3.0, 0.5))]}, ['a'])
        self.assertAlmostEqual(r['Forward']['correct'], 90.0)
        self.assertAlmostEqual(r['Backward']['correct'], 30.0)
        self.assertAlmostEqual(r['macro'], 60.0)
        self.assertAlmostEqual(r['oppositeAll'], 2.5)

    def test_gate(self):
        fails = lambda r: {x['key'] for x in r['rules'] if not x['ok']}
        self.assertTrue(self.judge(hold_back=(4, 10.0, 4.0, 0.5))['pass'])                                  # 후진 30 → 40%, 평균 +5%p
        self.assertEqual(fails(self.judge(hold_back=(4, 10.0, 3.2, 0.5))), {'holdoutGain'})                   # +1%p
        self.assertEqual(fails(self.judge(hold_back=(4, 10.0, 6.0, 0.5), hold_fwd=(4, 10.0, 8.5, 0.0))), {'holdoutNoDirDrop'})
        self.assertEqual(fails(self.judge(hold_back=(4, 10.0, 4.0, 1.0))), {'holdoutOpposite'})
        self.assertEqual(fails(self.judge(legacy={'base': 93.0, 'cand': 91.0})), {'legacy'})
        self.assertEqual(fails(self.judge(back_sec=5.0)), {'race'})

    def test_window_selection(self):
        w = lambda game, d, sdy, pf, pb, t: {'game': game, 'date': d, 'slot': 1, 'dir': 'fwd', 'sdy': sdy, 'pFwd': pf, 'pBack': pb, 'pNone': 0, 't': t, 'x': []}
        wins = [w('g1', 'a', 0.5, 0.6, 0.3, t) for t in range(10)] + [w('g1', 'a', 0.1, 0.6, 0.3, 99), w('g1', 'a', 0.5, 0.05, 0.95, 98), w('g2', 'b', 0.5, 0.6, 0.3, 1)]
        used, st = mi.select_windows(wins, ['a'], {'minSdy': 0.3, 'dropOpposite': 0.9, 'maxPerGameDir': 4})
        self.assertEqual((st['searchWindows'], st['lowMotion'], st['oppositeDropped'], st['thinned'], st['used']), (12, 1, 1, 6, 4))
        self.assertEqual([x['t'] for x in used], [0, 2, 5, 7])


if __name__ == '__main__':
    unittest.main(verbosity=1)
