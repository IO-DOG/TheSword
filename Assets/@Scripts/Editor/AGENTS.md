<!-- Parent: ../AGENTS.md -->
<!-- Generated: 2026-08-20 | Updated: 2026-12-06 -->

# Editor

## Purpose
에디터 전용 도구. 전부 `TheSword/` 메뉴 항목이면서 동시에 **`-executeMethod`로 헤드리스 실행**된다
(Unity 에디터를 띄우지 않고 검증·생성·녹화를 돌리기 위한 것). 런타임에는 빌드되지 않는다.

## Key Files
| File | Description |
|------|-------------|
| `GameBuild.cs` | 빌드 — `Prepare`(어드레서블 굽기) → `Windows`/`WindowsDemo` 를 **따로 두 번** 부른다(CLAUDE.md "사람이 해 볼 빌드 만들기"). 빌드마다 지도 보관본을 남긴다 |
| `FastChecks.cs` | 에디터에서 도는 빠른 자체 검사. `EditorBootData()` 가 어드레서블 없이 표를 올린다(예측·세이브 옮기기 대조용) |
| `ContentValidator.cs` | 100층 콘텐츠가 진행 가능한 형태인지 검증 (스테이지 그래프·맵·프리팹·레벨 테이블). 배치 모드에서 보고 뒤 에디터를 끝내 빌드 관문으로는 `Tools/validate_content.py` 를 쓴다 |
| `ProgressionTest.cs` | 1층→100층이 실제로 이어지는지 확인 |
| `MapBuilderSmokeTest.cs` | `MapBuilder`가 100층을 실제로 조립하는지 확인 |
| `MonsterArtSetup.cs` | 스프라이트 시트 → 애니메이션 클립 생성 후 맵/전투창 두 컨트롤러에 등록 |
| `AddressableSetup.cs` | `MapBuilder`가 런타임에 로드하는 프리팹을 Addressables("PreLoad" 라벨)에 등록 |
| `PlaythroughRecorder.cs` | `AutoPlayer` 봇을 돌리며 Unity Recorder로 통째로 녹화 (`DryRun`은 녹화 없이) |
| `HandFloorDump.cs` | 손수 만든 1~4층 프리팹 내용을 그대로 로그로 덤프 |
| `MapDecoSetup.cs` | 층 장식 프리팹(`Deco_CC_FFF`)을 굽는다 — 레이아웃을 다시 뽑으면 다시 굽는다 |
| `MeshyArtImport.cs` · `BossArtImport.cs` | 챕터 3D 벽·소품 들이기(`FitWall`) · 챕터 보스 그림 들이기 |
| `StoreCapture.cs` | 스토어 트레일러 클립 녹화(열린 에디터의 플레이 중에 부른다) |

## 실행

```bash
Unity.exe -quit -batchmode -nographics -projectPath . -executeMethod GameBuild.Prepare
Unity.exe -quit -batchmode -nographics -projectPath . -executeMethod GameBuild.Windows
Unity.exe -projectPath . -executeMethod MonsterArtSetup.Build
Unity.exe -projectPath . -executeMethod PlaythroughRecorder.Record
```

## For AI Agents

### Working In This Directory
- 새 몬스터 시트를 추가하면 **클립을 손으로 만들지 말고** `MonsterArtSetup.Wanted()`에 한 줄 넣고
  `Build`를 돌린다. 잘려 있지 않은 시트는 `NeedSlicing`에 넣으면 가로로 균등 분할한다
- 떨군 장비가 재생하는 `EquipItem_{id}` 상태도 같은 도구가 채운다 —
  **없는 상태를 재생하면 경고만 찍히고 그림이 안 나온다(= 떨어진 장비가 보이지 않는다)**
- 헤드리스 검증은 Unity 에디터가 프로젝트를 점유 중이면 돌지 않는다.
  같은 검사를 Unity 없이 하려면 `Tools/validate_content.py`
- 완주 검증(`ProgressionTest`, `PlaythroughRecorder`)은 세이브를 건드린다 —
  실행 전 세이브 초기화 여부를 확인할 것(`PlaythroughRecorder.ClearSaveData`)

### Testing Requirements
- 콘텐츠/맵 관련 변경 후에는 `Tools/validate_content.py` 부터, 에디터에서는 `FastChecks` → `MapBuilderSmokeTest` →
  봇 완주(`PlaythroughRecorder` 또는 Play 모드의 `AutoPlayer`) 순으로 본다

## Dependencies

### Internal
- `Managers/Contents/MapBuilder.cs`, `Managers/Core/DataManager.cs`, `AutoPlay/AutoPlayer.cs`

### External
- Addressables(에디터 API), Unity Recorder(`PlaythroughRecorder`만)

<!-- MANUAL: Any manually added notes below this line are preserved on regeneration -->
