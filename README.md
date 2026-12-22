# acCount Down

**GMTK Game Jam 2026** 출품작 · 주제 **"Count Down"** · 4일 · 1인 개발

**▶ 브라우저에서 플레이: https://nulma.github.io/accountdown/**

정해진 턴 안에 계좌 잔액을 **정확히 0원**으로 맞추는 턴제 덱빌딩 퍼즐입니다.
남아도 실패, 넘겨서 마이너스가 되어도 실패입니다. 가만히 있으면 매 턴 이자가 붙어 잔액이 늘어납니다.
이름은 **account(계좌) + count down(카운트다운)** 의 말장난이고, 주제를 연출이 아니라 승패 조건에 넣었습니다.

## 잼 결과

총 출품작 약 10,500개 중

| 부문 | 순위 |
|---|---|
| Artwork | #858 |
| Creativity | #1045 |
| Narrative | #1447 |

## 기술

- Unity 6 (6000.5), C#, DOTween
- **`AccountDown.Core`**: 잔액·이자·턴·카드·아이템 계산을 `UnityEngine` 없이 순수 C#으로 분리한 asmdef
- **`AccountDown.Data`**: 카드·아이템·계좌 정의 (ScriptableObject)
- **`Tools/BalanceHarness`**: Core를 에디터 밖에서 돌려 자동 생성된 계좌 수천 개의 난이도를 측정하는 콘솔 도구
  - `gen`: 풀 수 있는 계좌가 생성되는 비율
  - `greedy`: 단순 탐욕 플레이로도 이기는 비율 (너무 쉬운지)
  - `forgive`: 첫 수를 둔 뒤에도 이길 수 있는 비율 (한 번의 실수에 얼마나 가혹한지)

```bash
dotnet run --project Tools/BalanceHarness
```

## 문서

| 문서 | 내용 |
|---|---|
| [`Docs/기획서.md`](Docs/기획서.md) | 게임 기획 |
| [`Docs/밸런스_분석.md`](Docs/밸런스_분석.md) | 밸런스 분석 |
| [`Docs/UIUX_설계.md`](Docs/UIUX_설계.md) | UI/UX 설계 |
| [`Docs/기술스택.md`](Docs/기술스택.md) | 라이브러리·에셋 |
| [`Docs/CREDITS.md`](Docs/CREDITS.md) | 크레딧 |

## 크레딧

- **Music**: Kevin MacLeod (incompetech.com), CC BY 4.0
- **Sound effects**: Pixabay (Pixabay Content License), Kenney "Interface Sounds" (CC0)
- **Font**: neodgm by Eunbin Jeong (SIL OFL 1.1)
- **Art**: 이 프로젝트를 위해 직접 그림

잼 규칙에 따라 아트와 오디오에는 생성형 AI를 쓰지 않았습니다.

웹 빌드 배포 저장소: [NulMa/accountdown](https://github.com/NulMa/accountdown)
