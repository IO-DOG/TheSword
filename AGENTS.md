<!-- Generated: 2026-08-15 | Updated: 2026-12-06 -->

# TheSword

## Purpose
Unity 6000.3.10f1 (URP) 기반 "마탑 + 전투 예측" 게임의 소스 프로젝트. 씬 흐름은
`TitleScene → IntroScene → GameScene → EndingScene`. 던전은 100층이고 20층마다 챕터(테마)가 바뀐다.
Unity 에디터에서 열어 작업하고, 빌드는 에디터를 닫고 명령줄에서 `GameBuild.Prepare` → `GameBuild.Windows`(체험판 `WindowsDemo`)를 부른다(`CLAUDE.md` "사람이 해 볼 빌드 만들기"). 검증은 `Assets/@Scripts/Editor/`의
헤드리스 도구와 `Tools/`의 파이썬 시뮬레이터가 맡는다. 아키텍처·데이터 파이프라인 상세는 루트 `CLAUDE.md` 참조.

## Key Files
| File | Description |
|------|-------------|
| `CLAUDE.md` | 아키텍처(Manager Pattern), Addressables 로딩, 전투 특성·룬·챕터 테마, 데이터 파이프라인 정리 |
| `Packages/manifest.json` | Unity 패키지 의존성 (Addressables, Cinemachine, URP, Newtonsoft.Json, Steamworks.NET 등) |
| `ProjectSettings/ProjectVersion.txt` | Unity 에디터 버전 (6000.3.10f1) |
| `TheSword.sln` / `*.csproj` | Unity가 생성 — 손으로 고치지 않는다 |

## Subdirectories
| Directory | Purpose |
|-----------|---------|
| `Assets/` | 게임 콘텐츠 전체. `@` 접두사 폴더만 자체 제작물 (see `Assets/AGENTS.md`) |
| `Tools/` | 5~100층 콘텐츠 생성기 + 밸런스 시뮬레이터 (파이썬, Unity 불필요) (see `Tools/AGENTS.md`) |
| `Packages/` | Unity Package Manager 매니페스트 |
| `ProjectSettings/` | Unity 프로젝트 설정 (에디터에서만 수정) |
| `Steam/` | 출시 준비물 — 업적·통계·스토어 문구·SteamPipe·Deck 조작표. `python Steam/check_steam.py` 가 서로 맞는지 본다 |
| `Documents/` | 기획서 원본(`(구)기획서.pptx`)·출시 준비·재미 검증 보고서·일일 업데이트 기록·플레이테스트 안내 |
| `Build/` | 빌드 산출물 — `.gitignore`, 커밋하지 않는다 |
| `Recordings/` | `PlaythroughRecorder` 산출 영상 — 커밋 대상 아님 |
| `Library/`, `Temp/`, `obj/`, `Logs/`, `UserSettings/` | Unity 생성물 — 건드리지 않는다 |

## For AI Agents

### Working In This Directory
- 코드 작업은 전부 `Assets/@Scripts/` 하위에서 이루어진다
- 콘텐츠(층 레이아웃·몬스터 스탯·레벨 테이블)는 **손으로 고치지 않고 `Tools/`에서 생성**한다
- `.meta` 파일은 Unity가 생성/관리 — 대응 에셋과 함께 이동/삭제할 것, 단독으로 건드리지 말 것
- 커밋 메시지는 한국어 + `[ADD]`/`[FIX]` 태그 컨벤션

### Testing Requirements
- 자동화 유닛 테스트는 없다. 세 겹으로 확인한다:
  1. `cd Tools && python generate_content.py` — 밸런스·완주 시뮬레이션 (Unity 불필요, 가장 빠름)
  2. `python Tools/validate_content.py` — 산출물 정합성(빌드 관문. `ContentValidator` 는 배치 모드에서 에디터를 끝내 관문으로 못 쓴다)
  3. `python Tools/cscheck.py`(에디터 없이 컴파일) · `python Tools/rules_check.py`(규칙, 위반 0) · `python Tools/glyph_check.py`(Deck 글자, 0)
  4. Unity 에디터 Play 모드의 봇(`AutoPlayer`) 또는 `PlaythroughRecorder` — 실제 진행
- 완주 검증은 세이브를 건드린다. 분리 실행이 안 되고 시간이 오래 걸린다 —
  돌리기 전에 세이브 초기화 여부를 확인할 것

## Dependencies

### External
- Addressables 2.9.0 — 모든 런타임 리소스 로딩
- Newtonsoft.Json 3.2.2 — 데이터 테이블/세이브 직렬화
- URP 17.3.0, Cinemachine 2.10.5, DOTween(무료판, Assets/Plugins), TextMeshPro
- Steamworks.NET 2025.164.1 — `SteamManager`·`SteamHooks` 만 부른다(Steam 이 없으면 아무것도 안 한다)
- Unity Recorder 5.1.5 — `PlaythroughRecorder`만 사용

<!-- MANUAL: Any manually added notes below this line are preserved on regeneration -->
