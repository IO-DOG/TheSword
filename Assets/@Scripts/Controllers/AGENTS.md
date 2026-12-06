<!-- Parent: ../AGENTS.md -->
<!-- Generated: 2026-08-15 | Updated: 2026-12-06 -->

# Controllers

## Purpose
씬에 배치되거나 스폰되는 액터들의 MonoBehaviour 로직. 플레이어/몬스터/보스 전투와 이동,
카메라 추적, 포탈·트리거 처리.

## Key Files
| File | Description |
|------|-------------|
| `PlayerController.cs` | 칸 걸음(벽은 `PathMover` 와 같은 칸 탐침으로 잰다)·클릭 이동·줍기·문·기믹(물살·얼음·균열). 몬스터와 부딪히면 전투를 직접 열지 않고 `FightGate.Request` |
| `MonsterController.cs` | 칸에 선 몬스터(움직이지 않는다 — 부딪히면 전투창). 그림·색(`MonsterTint`)·바닥 앉히기·`MarkDead`. 보스의 베이스 클래스이기도 함 |
| `CameraController.cs` | 플레이어 추적 카메라 (`Define.DEFALUT_CAMERA_OFFSET` 기준) |
| `PortalController.cs` | 맵 간 이동 포탈. `Item/BossDoor`가 이를 상속 |
| `InteractObjectController.cs` | 범용 상호작용 오브젝트 감지/실행 |
| `BossEventTriggerController.cs` | 보스방 진입 트리거 → 보스전 연출 시작 |
| `BlackSlimeController.cs` | 블랙 슬라임 개별 로직 |
| `Boss/BossMonsterController.cs` | 보스 공통 추상 클래스 (`MonsterController` 상속) |
| `Boss/KingSlimeController.cs` | 킹슬라임 보스 패턴 |
| `Boss/SplitSlimeController.cs` | 분열 슬라임 보스 패턴 |
| `Boss/EnterKingSlime.cs` | 킹슬라임 보스전 진입 연출 |

## For AI Agents

### Working In This Directory
- 상속 사슬: `MonsterController` ← `BossMonsterController`(abstract) ← 개별 보스. 공통 동작 수정은 상위에서
- 스탯·데이터는 컨트롤러에 하드코딩하지 말고 `Managers.Data`의 테이블(MonsterDic 등)에서 읽는다
- 충돌 판정은 `Define.Layer`의 레이어 번호에 의존 — 레이어 변경 시 Define과 Unity 설정 동시 수정
- 스폰/제거는 `Managers.Object`와 활성화 딕셔너리(`MonsterActiveDic` 등)를 경유해야 세이브에 반영된다

- 광선/트리거가 맞힌 오브젝트에서 컴포넌트를 찾을 때는 `Util.Find<T>`(자신→자식→조상 자신)를 쓴다.
  몬스터는 **여럿인 것**이라 넓은 탐색을 쓰면 형제를 집는다 — 슬라임을 밀었는데 옆 칸 늑대와 전투가 열렸다
- **이펙트가 없어도 공격은 계속돼야 한다.** 무기 FX의 `Instantiate`가 null을 주는데 그대로
  `transform`을 만지면 공격 코루틴이 죽어 **그 전투 내내 한 번도 공격하지 못한다**. null 확인 후 건너뛸 것
- 파괴된 오브젝트를 붙잡은 트윈은 남지 않게 정리한다(`DOTween.Kill` 또는 `SetLink`)

### Common Patterns
- 연출(카메라 셰이크, 컷신)은 직접 구현하지 말고 `Managers.Directing` 호출
- 몬스터 특성 패시브는 컨트롤러가 아니라 `Class/CreatureClass.cs`의 `ITrait` 구현에 있다

## Dependencies

### Internal
- `Managers/` 전반, `Class/CreatureClass.cs`, `Utils/Define.cs`

### External
- DOTween, Cinemachine

<!-- MANUAL: Any manually added notes below this line are preserved on regeneration -->
