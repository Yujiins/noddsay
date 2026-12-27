# AI

게임 밖에서 동작 인식을 분석하고 개선하는 도구입니다. 실시간 인식 코드는 [frontend의 Motion/Camera](../frontend/Assets/_Project/Scripts/Motion/Camera)에 있습니다.

| 경로 | 내용 |
| --- | --- |
| `camera-recognition-report.py` | 경기 로그로 동작별 인식률 리포트 생성 |
| `motion-improve/motion_improve.py` | 판정 기준값 후보를 만들고 비교하는 파이프라인 |
| `motion-improve/rowing_forest.py` | 노 젓기 판정 모델(랜덤 포레스트) 재학습 |
| `test_camera_report_tutorial.py`, `motion-improve/test_motion_improve.py` | 테스트 |

게임이 요청한 동작을 정답으로 삼아 인식률을 재고, 나아진 후보만 사람이 승인하는 방식입니다. 자동 배포는 하지 않습니다.

테스트는 저장소 최상위 폴더에서 실행합니다.

```bash
python -m unittest ai/test_camera_report_tutorial.py
python -I -X utf8 ai/motion-improve/test_motion_improve.py
```

관련 문서: [파이프라인 사용법](motion-improve/README.md) · [docs/ai](../docs/README.md#ai)
