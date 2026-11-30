using System;
using System.IO;
using UnityEngine;

/// <summary>
/// 플레이 기록 — 2026-11-30 오너: "본편 테스트에서 사망 횟수와 함께, 어느 층에서 멈춰 경로를 다시 생각했는지 보고 싶다".
/// 층을 떠날 때마다 한 줄(JSON)을 세이브 폴더의 PlayLog.jsonl 에 덧붙인다: 머문 시간, 서 있던 시간(가장 길게·합·횟수),
/// 도감·예측을 연 횟수, 죽음, 싸움 수(켜진 화로 방 싸움 수), 들고 날 때의 HP·열쇠, 금고·밸브·갈림길 문을 열었는지.
/// 네트워크로는 아무것도 보내지 않는다 — 테스터가 그 파일을 직접 보내 줘야 볼 수 있다. 봇 판은 적지 않는다.
/// 읽는 도구: Tools/playlog_report.py. 기록이 실패해도 게임은 그대로 간다(예외를 삼킨다).
/// </summary>
public static class PlayLog
{
    public const string FileName = "PlayLog.jsonl";
    const float IdleMin = 4f;               // 이만큼 넘게 한 칸에 서 있으면 "멈춰서 생각했다" 로 센다 (싸움·대사·메뉴는 빼고)
    const long MaxBytes = 4L * 1024 * 1024;  // 파일이 이보다 크면 더 적지 않는다

    [Serializable]
    class Row
    {
        public string at, build, run, mode, end, keysIn, keysOut;
        public int floor, level;
        public float seconds, idleLongest, idleTotal;
        public int idles, manual, forecastToggles, deaths, fights, litFights;
        public int hpIn, hpOut, maxHp;
        public int vault, valve, fork;      // -1 그 층에 없다 · 0 닫힌 채 떠났다 · 1 열었다
        public int furnace;                 // -1 화로 없음 · 0 끄고 떠났다 · 1 켠 채 떠났다
    }

    static Row s_row;
    static float s_idle;
    static Vector3 s_cell;
    static string s_endedRun;           // 결말을 본 판 — 결말 화면에서 100층 줄을 다시 열지 않는다
    static bool s_broken;               // 기록하다 예외가 났다 — 이 실행에서는 더 적지 않는다(프레임마다 경고가 쌓이지 않게)
    static FloorFurnace s_furnace;      // 그 층의 화로 — 챕터를 넘으면 맵이 다시 지어져 떠난 뒤에는 못 묻는다. 머무는 동안 적어 둔다

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        s_row = null;
        s_idle = 0f;
        s_cell = Vector3.zero;
        s_furnace = null;
        s_endedRun = null;
        s_broken = false;
    }

    // GameEvents 는 SubsystemRegistration 에서 구독자를 비우므로 그 뒤(BeforeSceneLoad)에 붙는다(SteamHooks 와 같다).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        GameEvents.BattleEnded += OnBattleEnded;
        GameEvents.EndingReached += ending =>
        {
            if (s_row != null && string.IsNullOrEmpty(s_row.run) == false)
                s_endedRun = s_row.run;
            Close("ending:" + ending);
        };
        Application.quitting -= OnQuit;
        Application.quitting += OnQuit;
    }

    static void OnQuit()
    {
        if (Managers.IsAlive)       // 끄는 중에 매니저를 새로 만들지 않는다
            Close("quit");
    }

    /// <summary>도감(M)을 열었다.</summary>
    public static void Manual() { if (s_row != null) s_row.manual++; }

    /// <summary>맵 위 예측을 켜거나 껐다(V).</summary>
    public static void ForecastToggled() { if (s_row != null) s_row.forecastToggles++; }

    // 줄을 여는 것은 Tick 이 한다(지금 층이 열린 줄의 층과 다르면) — FloorEntered 는 계단·워프에서만 오고 이어하기·체크포인트 불러오기에서는
    // 안 와서, 이벤트로 열던 때는 불러온 첫 층이 통째로 빠졌다.
    static void Open(GameManager g, int floor, string run)
    {
        try
        {
            s_row = new Row
            {
                at = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
#if DEMO
                build = Application.version + "-demo",
#else
                build = Application.version,
#endif
                mode = g.PlayerData.Mode.ToString(), run = run, floor = floor, level = g.PlayerData.Level,
                hpIn = Mathf.RoundToInt(g.PlayerData.CurHP), maxHp = Mathf.RoundToInt(g.PlayerData.MaxHP), keysIn = Keys(),
            };
            s_row.hpOut = s_row.hpIn;
            s_row.furnace = -1;
            s_idle = 0f;
            s_cell = g.Player._cellPos;
            s_furnace = null;
        }
        catch (Exception e)
        {
            s_row = null;
            Debug.LogWarning($"[PlayLog] 층 기록을 열지 못했다: {e.Message}");
        }
    }

    static void OnBattleEnded(int monsterId, bool won)
    {
        if (s_row == null)
            return;
        s_row.fights++;
        if (won == false)
            s_row.deaths++;     // Records 와 같은 셈 — 진 싸움 = 쓰러짐
        if (FloorFurnace.AttackMul(monsterId) > 1f)
            s_row.litFights++;
    }

    /// <summary>Managers.Update 가 매 프레임 부른다. 지금 층이 열린 줄과 다르면 줄을 닫아 적고 새로 연다. 메뉴가 떠 있으면(timeScale 0) 세지 않는다.</summary>
    public static void Tick()
    {
        if (s_broken)
            return;
        try
        {
            Step();
        }
        catch (Exception e)
        {
            s_broken = true;
            s_row = null;
            Debug.LogWarning($"[PlayLog] 기록을 멈춘다: {e.Message}");
        }
    }

    static void Step()
    {
        GameManager g = Managers.IsAlive ? Managers.Game : null;
        if (g == null || g.Player == null || g.PlayerData == null)     // 타이틀·씬을 넘는 중
        {
            if (s_row != null && g != null)
                Close("left");      // 판을 떠났다 — 다음 판의 열쇠·문 상태로 닫히지 않게 지금 적는다
            return;
        }
        if (GameEvents.IsAutoPlaying)
        {
            Close("bot");       // 사람이 하던 줄은 닫아 적고, 봇 판은 적지 않는다
            return;
        }
        if (Time.timeScale <= 0f)
            return;
        // 죽어서 그 층 입구로 돌아온 것·이 층 다시 시작은 같은 줄을 잇는다 — 그 층에서 헤맨 시간이 한 줄에 모인다.
        int floor = g.PlayerData.CurStageid + 1;
        string run = g.PlayerData.Ledger != null ? g.PlayerData.Ledger.RunId ?? "" : "";
        if (s_row == null || s_row.floor != floor || s_row.run != run)
        {
            Close("exit");
            if (run.Length > 0 && run == s_endedRun)
                return;             // 결말을 본 판의 마지막 층 — 결말 화면의 시간을 새 줄로 세지 않는다
            Open(g, floor, run);
            if (s_row == null)
                return;
        }
        // 그 층의 화로 — 챕터를 넘는 중에는 맵이 아직 없을 수 있어 찾을 때까지 묻는다(화로 층에서만).
        if (s_furnace == null && GeneratedGimmicks.Furnaces.ContainsKey(floor)
            && g.Maps != null && g.Maps.TryGetValue(floor - 1, out GameObject map) && map != null)
            s_furnace = map.GetComponent<FloorFurnace>();
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);     // 끊긴 프레임의 몇 초를 한 번에 더하지 않는다
        s_row.seconds += dt;
        // 떠날 때의 값은 머무는 동안 적어 둔다 — 층을 옮긴 뒤(제단에서 HP 를 냈다·챕터 맵이 다시 지어졌다)에 재면 이 층의 것이 아니다.
        s_row.hpOut = Mathf.RoundToInt(g.PlayerData.CurHP);
        if (s_furnace != null)
            s_row.furnace = s_furnace.IsLit ? 1 : 0;
        Vector3 cell = g.Player._cellPos;
        if (g.OnBattle || g.OnConversation || g.OnDirect || cell != s_cell)
        {
            FlushIdle();
            s_cell = cell;
            return;
        }
        s_idle += dt;
    }

    static void FlushIdle()
    {
        if (s_row != null && s_idle >= IdleMin)
        {
            s_row.idles++;
            s_row.idleTotal += s_idle;
            s_row.idleLongest = Mathf.Max(s_row.idleLongest, s_idle);
        }
        s_idle = 0f;
    }

    static void Close(string why)
    {
        Row row = s_row;
        s_row = null;
        if (row == null)
            return;
        try
        {
            if (s_idle >= IdleMin)
            {
                row.idles++;
                row.idleTotal += s_idle;
                row.idleLongest = Mathf.Max(row.idleLongest, s_idle);
            }
            s_idle = 0f;
            row.end = why;
            row.keysOut = Keys();
            row.vault = DoorState(GeneratedStory.VaultDoors, row.floor);
            row.valve = DoorState(GeneratedStory.ValveDoors, row.floor);
            row.fork = DoorState(GeneratedStory.ForkDoors, row.floor);
            string path = Path.Combine(SaveStore.DirectoryPath, FileName);
            if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                return;
            File.AppendAllText(path, JsonUtility.ToJson(row) + "\n");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[PlayLog] 층 기록을 적지 못했다: {e.Message}");
        }
    }

    static string Keys()
    {
        KeyInventory inv = Managers.Game.KeyInventory;
        return inv != null && inv._keys != null ? string.Join("/", inv._keys) : "";
    }

    static int DoorState(int[] table, int floor)
    {
        if (floor >= table.Length || table[floor] < 0)
            return -1;
        return Managers.Data.DoorActiveDic.TryGetValue(table[floor], out bool closed) && closed ? 0 : 1;
    }
}
