using Data;
using DG.Tweening;
using Newtonsoft.Json;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class KeyInventory
{
    const int NUM_OF_KEYS = ConsumableItem.NUM_OF_KEYS;
    public List<int> _keys = new List<int>(NUM_OF_KEYS);
    const float TellHold = 0.5f;
    Door _toldDoor;         // 금고 알림(152)을 막 닫은 문과 그 기한 — TryUseKey
    float _toldUntil;
    public void InitKeyInventory()
    {
        // 새 게임에서는 이 함수가 LoadGame 끝에서만 불려서 아예 안 돌 때가 있다.
        // 그러면 _keys 가 빈 채로 남고, ShowKeySlot 이 그걸 인덱싱하다 터져서
        // UI_GameScene.Init 이 통째로 끊긴다 — 맵도 플레이어 배치도 안 된다.
        // 여러 번 불려도 칸이 늘어나지 않도록 개수를 맞춰서 채운다.
        List<int> saved = Managers.Game.PlayerData.KeyInventory;
        if (saved == null)
        {
            saved = new List<int>();
            Managers.Game.PlayerData.KeyInventory = saved;
        }
        while (saved.Count < ConsumableItem.NUM_OF_KEYS)
            saved.Add(0);

        _keys = saved;
    }

    /// <summary>열쇠 칸이 아직 없으면 채운다. 어디서 불려도 안전하다.</summary>
    public void EnsureKeys()
    {
        if (_keys == null || _keys.Count < NUM_OF_KEYS)
            InitKeyInventory();
    }

    public void AddItem(ConsumableItem item)
    {
        // 줍기는 이미 그 아이템을 쓴 것으로 적었다 — 여기서 칸이 비어 터지면 열쇠가 영영 사라진다(TryUseKey·ShowKeySlot 과 같은 문).
        EnsureKeys();
        int id = item.id;
        if (id < NUM_OF_KEYS)
        {
            _keys[id]++;
            if (id == 0)
                PlayerPrefs.SetInt("ISOPENGREENKEY", 1);
            if (id == 1)
                PlayerPrefs.SetInt("ISOPENYELLOWKEY", 1);
            if (id == 2)
                PlayerPrefs.SetInt("ISOPENREDKEY", 1);
            if (Managers.Game.Player._keyInventory.transform.GetChild(id).gameObject.activeSelf == false)
            {
                Managers.Game.Player._keyInventory.transform.GetChild(id).gameObject.SetActive(true);
            }
            ShowKeySlot(Managers.Game.Player._keyInventory);
            Managers.Game.PlayerData.KeyInventory = _keys;
        }
    }

    public bool TryUseKey(GameObject door)
    {
        EnsureKeys();

        // 예전에는 GetComponentInChildren 과 GetComponent 를 섞어 썼다.
        // 생성된 층은 문 타일의 계층이 달라서 후자가 null 이 되고,
        // 그 자리에서 예외가 나 문이 영영 안 열렸다.
        Door d = Door.Find(door);
        if (d == null)
        {
            Debug.LogWarning($"[열쇠] {door.name} 에서 Door 를 못 찾았다");
            return false;
        }

        int idx = d._keyIndex;
        if (idx < 0 || idx >= _keys.Count || _keys[idx] == 0)
            return false;
        int stranded = StrandedFloor(d);
        if (stranded > 0)
        {
            bool valve = IsFloorDoor(GeneratedStory.ValveDoors, d);
            // 알림을 닫고 0.5초 안에 같은 문에 또 부딪히면 조용히 넘긴다 — 방향을 쥔 채 닫으면 다음 걸음이 곧장 다시 부딪혀
            // 창이 끝없이 다시 떴다(FatalFightGuard·보스방 확인과 같은 몫).
            if (ReferenceEquals(d, _toldDoor) && Time.unscaledTime < _toldUntil)
            {
                _toldUntil = Time.unscaledTime + TellHold;
                return false;
            }
            UI_ConfirmPopup.Tell(string.Format(Managers.GetString(valve ? Define.VALVE_KEY_NEEDED : Define.VAULT_KEY_NEEDED), stranded), () =>
            {
                _toldDoor = d;
                _toldUntil = Time.unscaledTime + TellHold;
            });
            return false;
        }

        Managers.Data.DoorActiveDic[d._doorIndex_forActive] = false;
        _keys[idx]--;
        ShowKeySlot(Managers.Game.Player._keyInventory);
        return true;
    }

    /// <summary>그 문을 지금 열 수 있는가(열쇠가 있고 금고·밸브 문 가드에 안 걸린다) — 길찾기(PathMover)가 묻는다. 알림은 띄우지 않는다.</summary>
    public bool CanOpen(Door d)
    {
        EnsureKeys();
        if (d == null)
            return false;
        int idx = d._keyIndex;
        return idx >= 0 && idx < _keys.Count && _keys[idx] > 0 && StrandedFloor(d) == 0;
    }

    static bool IsFloorDoor(int[] table, Door door)
    {
        int floor = Managers.Game.PlayerData.CurStageid + 1;
        return floor < table.Length && table[floor] == door._doorIndex_forActive;
    }

    /// <summary>
    /// 금고(네 번째 문)나 밸브 문에 이 열쇠를 쓰면 큰길 문을 열 열쇠가 모자라는가 — 그 층 번호(1 부터), 아니면 0.
    /// 밸브 문(용광로의 '금고냐 밸브냐', 11-30)은 화로 방 앞 구역에 서서, 그 층의 같은 색 큰길 문이 아직 닫혀 있을 수 있다 —
    /// 이 층 몫부터 남긴다(남는 열쇠로만 열린다). 그 아래는 예전부터의 아래층 금고 이야기다:
    /// 아래층 금고(네 번째 문)에 이 열쇠를 쓰면 가장 높이 올라온 층의 큰길 문을 열 열쇠가 모자라는가.
    /// 큰길 열쇠는 층마다 문 수만큼만 있다. 위층 첫 구역의 초록 열쇠는 내려가는 계단 옆이고 아래층 금고는 올라오는 계단 옆이라,
    /// 내려가 금고를 열고 오면 그 층을 영영 못 넘었고 오르내릴 때마다 체크포인트도 그 상태로 덮였다.
    /// 같은 층의 금고는 마지막 구역에 있어(layout_gen.check_vault_safe) 그 앞에서는 큰길 문이 다 열려 있다 — 늘 0 이다.
    /// ponytail: 아직 안 주운 여분 열쇠는 세지 않는다 — 줍고 오면 열린다.
    /// </summary>
    int StrandedFloor(Door door)
    {
        GameManager.CurPlayerData p = Managers.Game.PlayerData;
        bool valve = IsFloorDoor(GeneratedStory.ValveDoors, door);
        if (valve == false && IsFloorDoor(GeneratedStory.VaultDoors, door) == false)
            return 0;
        int need = 0;
        if (valve)
        {
            need += MainDoorNeed(p.CurStageid, door._keyIndex);
            if (_keys[door._keyIndex] - 1 < need)
                return p.CurStageid + 1;
        }
        int top = p.FirstEnterMapCheck != null ? p.FirstEnterMapCheck.LastIndexOf(true) : -1;
        if (top <= p.CurStageid)
            return 0;
        need += MainDoorNeed(top, door._keyIndex);
        return _keys[door._keyIndex] - 1 < need ? top + 1 : 0;
    }

    /// <summary>그 층(0 부터)의 닫힌 큰길 문 가운데 그 색 열쇠를 손에서 내줘야 하는 수 — 아직 바닥에 있는 큰길 열쇠 몫은 뺀다.</summary>
    static int MainDoorNeed(int stage, int keyIndex)
    {
        if (Managers.Data.MapDic.TryGetValue(stage, out MapData map) == false || map.Objects == null)
            return 0;
        int topVault = stage + 1 < GeneratedStory.VaultDoors.Length ? GeneratedStory.VaultDoors[stage + 1] : -1;
        int topValve = stage + 1 < GeneratedStory.ValveDoors.Length ? GeneratedStory.ValveDoors[stage + 1] : -1;
        int topSpare = stage + 1 < GeneratedStory.SpareKeys.Length ? GeneratedStory.SpareKeys[stage + 1] : -1;
        // 갈림길 노랑 문(지도 v2)은 닫혀 있어도 정예 길이 돈다 — 그 문 몫의 열쇠를 남겨 둘 까닭이 없다.
        int topFork = stage + 1 < GeneratedStory.ForkDoors.Length ? GeneratedStory.ForkDoors[stage + 1] : -1;
        int need = 0;
        foreach (ObjectData obj in map.Objects)
        {
            // 색은 MapBuilder.BuildDoor 와 같은 셈 — 셀 코드 3·6 초록, 4·7 노랑, 5·8 빨강.
            if (obj.ObjectType == (int)Define.ObjectType.Door && obj.Count != topVault && obj.Count != topValve && obj.Count != topFork
                && (obj.Id - 3) % NUM_OF_KEYS == keyIndex
                && Managers.Data.DoorActiveDic.TryGetValue(obj.Count, out bool closed) && closed)
                need++;
            // 그 층의 큰길 열쇠가 아직 바닥에 있으면 그 문 몫은 그것이 맡는다 — 색마다 열쇠는 제 색 문 앞의 방(다른 색 문 너머)에
            // 있어서, 이 색을 금고에 써도 못 줍게 되지 않는다. 그것까지 세지 않으면 워프로 옛 금고에 가져온 진짜 여분도 막혔다.
            // 골방의 여분 열쇠(파수꾼 뒤)와 둘 중 하나는 셈하지 않는다 — 꼭 얻는다고 볼 수 없다. 열쇠는 소비 아이템 0~2(색 순서).
            else if (obj.ObjectType == (int)Define.ObjectType.CItem && obj.Id == keyIndex && obj.ChoiceGroup == 0
                     && obj.Count != topSpare && Managers.Data.CItemActiveDic.TryGetValue(obj.Count, out bool lying) && lying)
                need--;
        }
        return Mathf.Max(0, need);      // 층마다 0 아래로는 안 내린다 — 한 층의 남는 바닥 열쇠가 다른 층 몫을 지우면 안 된다
    }

    public void ShowKeySlot(GameObject keyInventory)
    {
        if (keyInventory == null)
            return;

        EnsureKeys();

        int slots = Mathf.Min(NUM_OF_KEYS, keyInventory.transform.childCount);
        for (int i = 0; i < slots && i < _keys.Count; i++)
        {
            KeyMark.Badge(keyInventory.transform.GetChild(i), i);   // 문 위의 것과 같은 모양 — 색 없이도 짝짓는다
            TMP_Text text = keyInventory.transform.GetChild(i).GetComponentInChildren<TMP_Text>();
            if (text != null)
                text.text = _keys[i].ToString();
        }
    }
}
