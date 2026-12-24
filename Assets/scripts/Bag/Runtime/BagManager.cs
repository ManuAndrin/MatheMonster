using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public enum BagKind { Regular, Monster }

public struct BagEntryState : INetworkSerializable, System.IEquatable<BagEntryState>
{
    public FixedString64Bytes Content;
    public int Count;

    public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
    {
        s.SerializeValue(ref Content);
        s.SerializeValue(ref Count);
    }

    public bool Equals(BagEntryState other) => Content.Equals(other.Content) && Count == other.Count;
}

public class BagManager : NetworkBehaviour
{
    public static BagManager Instance { get; private set; }

    [SerializeField] private BagLibrary library;
    [SerializeField] private BagLibrary monsterLibrary;

    // Networked pools (server authoritative) — one per kind.
    private NetworkList<BagEntryState> _regularNetworkPool;
    private NetworkList<BagEntryState> _monsterNetworkPool;

    // Offline pools — one per kind.
    private List<BagEntryState> _regularOfflinePool = new List<BagEntryState>();
    private List<BagEntryState> _monsterOfflinePool = new List<BagEntryState>();

    private System.Action<string> PendingDrawCallback;
    private BagKind _pendingDrawKind;

    // Shared online state.
    private readonly NetworkVariable<byte> _regularActiveIndex = new(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<byte> _monsterActiveIndex = new(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<ulong> _editingClientId = new(
        ulong.MaxValue, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private int _regularOfflineIndex = 0;
    private int _monsterOfflineIndex = 0;
    private string _regularCustomBagId = "";
    private string _monsterCustomBagId = "";

    // Which bag the editor is currently operating on (offline UX only).
    // Set by BagPanelUI.Open(kind). Defaults to Regular.
    public BagKind ActiveDrawBag { get; set; } = BagKind.Regular;

    // ==================================================================
    // Public read-only views
    // ==================================================================

    public bool IsOnline =>
        NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

    public BagLibrary Library => library;
    public BagLibrary MonsterLibrary => monsterLibrary;

    public int GetActiveIndex(BagKind kind)
    {
        if (IsOnline)
            return kind == BagKind.Regular ? _regularActiveIndex.Value : _monsterActiveIndex.Value;
        return kind == BagKind.Regular ? _regularOfflineIndex : _monsterOfflineIndex;
    }

    public int ActiveBagIndex => GetActiveIndex(ActiveDrawBag);

    public ulong EditingClientId => IsOnline ? _editingClientId.Value : ulong.MaxValue;

    public bool IsBeingEditedBySomeone =>
        EditingClientId != ulong.MaxValue && EditingClientId != LocalClientId;

    private ulong LocalClientId =>
        (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            ? NetworkManager.Singleton.LocalClientId
            : 0UL;

    // ==================================================================
    // Lifecycle
    // ==================================================================

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        _regularNetworkPool = new NetworkList<BagEntryState>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        _monsterNetworkPool = new NetworkList<BagEntryState>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    }

    private void Start()
    {
        if (!IsOnline)
        {
            _regularOfflineIndex = Mathf.Clamp(
                PlayerPrefs.GetInt("RegularBagIndex", 0), 0,
                library != null && library.Count > 0 ? library.Count - 1 : 0);
            _monsterOfflineIndex = Mathf.Clamp(
                PlayerPrefs.GetInt("MonsterBagIndex", 0), 0,
                monsterLibrary != null && monsterLibrary.Count > 0 ? monsterLibrary.Count - 1 : 0);

            _regularCustomBagId = PlayerPrefs.GetString("RegularCustomBagId", "");
            _monsterCustomBagId = PlayerPrefs.GetString("MonsterCustomBagId", "");

            // The main menu scene has no BagManager, so it saves only the
            // selected set ID. Resolve its asset-backed pairing once this
            // scene's BagManager and its libraries are available.
            ApplySavedBagSetSelection();

            ResetOffline(BagKind.Regular);
            ResetOffline(BagKind.Monster);
        }
    }

    
    private void ApplySavedBagSetSelection()
    {
        string selectedSetId = PlayerPrefs.GetString("SelectedBagSetId", "");
        if (string.IsNullOrWhiteSpace(selectedSetId)) return;

        BagSetLibraryStore.SetData set = BagSetLibraryStore.Find(selectedSetId);
        if (set == null) return;

        ApplySavedBagReference(BagKind.Regular, BagSetLibraryStore.GetBag(set, BagKind.Regular));
        ApplySavedBagReference(BagKind.Monster, BagSetLibraryStore.GetBag(set, BagKind.Monster));
    }

    private void ApplySavedBagReference(BagKind kind, string reference)
    {
        if (string.IsNullOrEmpty(reference))
        {
            RequestClearBag(kind);
            return;
        }

        if (reference.StartsWith("official:"))
        {
            int index;
            if (int.TryParse(reference.Substring("official:".Length), out index))
                RequestSelectBag(kind, index);
            else
                RequestClearBag(kind);
            return;
        }

        if (reference.StartsWith("custom:"))
        {
            string customId = reference.Substring("custom:".Length);
            if (!RequestSelectCustomBag(kind, customId))
                RequestClearBag(kind);
            return;
        }

        RequestClearBag(kind);
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            ResetServerSide(BagKind.Regular);
            ResetServerSide(BagKind.Monster);

            if (NetworkManager != null)
                NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && NetworkManager != null)
            NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
    }

    private void OnClientDisconnected(ulong id)
    {
        if (IsServer && _editingClientId.Value == id)
            _editingClientId.Value = ulong.MaxValue;
    }

    // ==================================================================
    // Pool accessors
    // ==================================================================

    private List<BagEntryState> GetOfflinePool(BagKind kind) =>
        kind == BagKind.Regular ? _regularOfflinePool : _monsterOfflinePool;

    private NetworkList<BagEntryState> GetNetworkPool(BagKind kind) =>
        kind == BagKind.Regular ? _regularNetworkPool : _monsterNetworkPool;

    // ==================================================================
    // Queries
    // ==================================================================

    public int RemainingCount(BagKind kind)
    {
        int total = 0;
        if (IsOnline)
        {
            var pool = GetNetworkPool(kind);
            foreach (var e in pool) total += e.Count;
        }
        else
        {
            var pool = GetOfflinePool(kind);
            foreach (var e in pool) total += e.Count;
        }
        return total;
    }

    public int RemainingCount() => RemainingCount(ActiveDrawBag);

    public bool IsEmpty(BagKind kind) => RemainingCount(kind) == 0;
    public bool IsEmpty() => IsEmpty(ActiveDrawBag);

    public List<(string content, int count)> GetEntriesSnapshot(BagKind kind)
    {
        var list = new List<(string, int)>();
        if (IsOnline)
        {
            var pool = GetNetworkPool(kind);
            foreach (var e in pool) list.Add((e.Content.ToString(), e.Count));
        }
        else
        {
            var pool = GetOfflinePool(kind);
            foreach (var e in pool) list.Add((e.Content.ToString(), e.Count));
        }
        return list;
    }

    public List<(string content, int count)> GetEntriesSnapshot() => GetEntriesSnapshot(ActiveDrawBag);

    // ==================================================================
    // Bag selection
    // ==================================================================

    public void RequestSelectBag(BagKind kind, int index)
    {
        var lib = kind == BagKind.Regular ? library : monsterLibrary;
        if (lib == null || index < 0 || index >= lib.Count) return;

        if (!IsOnline)
        {
            if (kind == BagKind.Regular)
            {
                _regularOfflineIndex = index;
                _regularCustomBagId = "";
            }
            else
            {
                _monsterOfflineIndex = index;
                _monsterCustomBagId = "";
            }

            PlayerPrefs.SetInt(kind == BagKind.Regular ? "RegularBagIndex" : "MonsterBagIndex", index);
            PlayerPrefs.DeleteKey(kind == BagKind.Regular ? "RegularCustomBagId" : "MonsterCustomBagId");
            PlayerPrefs.DeleteKey(kind == BagKind.Regular ? "RegularBagEmpty" : "MonsterBagEmpty");
            PlayerPrefs.Save();
            ResetOffline(kind);
            return;
        }

        if (IsServer) { SelectBagServerSide(kind, index); return; }
        RequestSelectBagServerRpc(kind, (byte)index);
    }

    /// <summary>
    /// Selects one of this device's custom bags for offline play. Custom bag
    /// definitions are local data and are deliberately not replicated by NGO.
    /// Multiplayer lobby bag snapshots use the WebSocket match protocol instead.
    /// </summary>
    public bool RequestSelectCustomBag(BagKind kind, string customBagId)
    {
        if (IsOnline) return false;
        var bag = CustomBagLibraryStore.Find(customBagId);
        if (bag == null || bag.kind != kind) return false;

        if (kind == BagKind.Regular) _regularCustomBagId = customBagId;
        else _monsterCustomBagId = customBagId;

        PlayerPrefs.SetString(kind == BagKind.Regular ? "RegularCustomBagId" : "MonsterCustomBagId", customBagId);
        PlayerPrefs.DeleteKey(kind == BagKind.Regular ? "RegularBagEmpty" : "MonsterBagEmpty");
        PlayerPrefs.Save();
        ResetOffline(kind);
        return true;
    }

    public string GetActiveCustomBagId(BagKind kind) =>
        kind == BagKind.Regular ? _regularCustomBagId : _monsterCustomBagId;

    /// <summary>Clears one bag slot. An intentionally empty slot stays empty across restarts.</summary>
    public bool RequestClearBag(BagKind kind)
    {
        if (IsOnline) return false;
        if (kind == BagKind.Regular) _regularCustomBagId = "";
        else _monsterCustomBagId = "";
        PlayerPrefs.DeleteKey(kind == BagKind.Regular ? "RegularCustomBagId" : "MonsterCustomBagId");
        PlayerPrefs.SetInt(kind == BagKind.Regular ? "RegularBagEmpty" : "MonsterBagEmpty", 1);
        PlayerPrefs.Save();
        ResetOffline(kind);
        return true;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestSelectBagServerRpc(BagKind kind, byte index, RpcParams rpcParams = default)
    {
        if (!IsServer) return;
        if (_editingClientId.Value != ulong.MaxValue) return;
        SelectBagServerSide(kind, index);
    }

    private void SelectBagServerSide(BagKind kind, int index)
    {
        if (kind == BagKind.Regular) _regularActiveIndex.Value = (byte)index;
        else                          _monsterActiveIndex.Value = (byte)index;
        ResetServerSide(kind);
        _editingClientId.Value = ulong.MaxValue;
    }

    // ==================================================================
    // Editing lock
    // ==================================================================

    public void RequestBeginEdit()
    {
        if (!IsOnline) return;
        if (IsServer) BeginEditServerSide(LocalClientId);
        else RequestBeginEditServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestBeginEditServerRpc(RpcParams rpcParams = default)
    {
        if (!IsServer) return;
        BeginEditServerSide(rpcParams.Receive.SenderClientId);
    }

    private void BeginEditServerSide(ulong clientId)
    {
        if (_editingClientId.Value != ulong.MaxValue && _editingClientId.Value != clientId) return;
        _editingClientId.Value = clientId;
    }

    public void RequestEndEdit()
    {
        if (!IsOnline) return;
        if (IsServer) EndEditServerSide(LocalClientId);
        else RequestEndEditServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestEndEditServerRpc(RpcParams rpcParams = default)
    {
        if (!IsServer) return;
        EndEditServerSide(rpcParams.Receive.SenderClientId);
    }

    private void EndEditServerSide(ulong clientId)
    {
        if (_editingClientId.Value == clientId) _editingClientId.Value = ulong.MaxValue;
    }

    // ==================================================================
    // Entry edits
    // ==================================================================

    public void RequestAddEntry(string content, int count) => RequestAddEntry(ActiveDrawBag, content, count);

    public void RequestAddEntry(BagKind kind, string content, int count)
    {
        if (string.IsNullOrEmpty(content) || count <= 0) return;
        if (!IsOnline) { AddEntryOffline(kind, content, count); return; }
        if (IsServer) AddEntryServerSide(kind, content, count, LocalClientId);
        else RequestAddEntryServerRpc(kind, content, count);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestAddEntryServerRpc(BagKind kind, string content, int count, RpcParams rpcParams = default)
    {
        if (!IsServer) return;
        AddEntryServerSide(kind, content, count, rpcParams.Receive.SenderClientId);
    }

    private void AddEntryServerSide(BagKind kind, string content, int count, ulong sender)
    {
        if (_editingClientId.Value != sender) return;
        var pool = GetNetworkPool(kind);
        for (int i = 0; i < pool.Count; i++)
        {
            var e = pool[i];
            if (e.Content.ToString() == content) { e.Count += count; pool[i] = e; return; }
        }
        pool.Add(new BagEntryState { Content = content, Count = count });
    }

    private void AddEntryOffline(BagKind kind, string content, int count)
    {
        var pool = GetOfflinePool(kind);
        for (int i = 0; i < pool.Count; i++)
        {
            var e = pool[i];
            if (e.Content.ToString() == content) { e.Count += count; pool[i] = e; return; }
        }
        pool.Add(new BagEntryState { Content = content, Count = count });
    }

    public void RequestSetEntryCount(string content, int newCount) => RequestSetEntryCount(ActiveDrawBag, content, newCount);

    public void RequestSetEntryCount(BagKind kind, string content, int newCount)
    {
        if (string.IsNullOrEmpty(content)) return;
        if (!IsOnline) { SetCountOffline(kind, content, newCount); return; }
        if (IsServer) SetCountServerSide(kind, content, newCount, LocalClientId);
        else RequestSetEntryCountServerRpc(kind, content, newCount);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestSetEntryCountServerRpc(BagKind kind, string content, int newCount, RpcParams rpcParams = default)
    {
        if (!IsServer) return;
        SetCountServerSide(kind, content, newCount, rpcParams.Receive.SenderClientId);
    }

    private void SetCountServerSide(BagKind kind, string content, int newCount, ulong sender)
    {
        if (_editingClientId.Value != sender) return;
        var pool = GetNetworkPool(kind);
        for (int i = 0; i < pool.Count; i++)
        {
            var e = pool[i];
            if (e.Content.ToString() != content) continue;
            if (newCount <= 0) { pool.RemoveAt(i); return; }
            e.Count = newCount; pool[i] = e; return;
        }
        if (newCount > 0) pool.Add(new BagEntryState { Content = content, Count = newCount });
    }

    private void SetCountOffline(BagKind kind, string content, int newCount)
    {
        var pool = GetOfflinePool(kind);
        for (int i = 0; i < pool.Count; i++)
        {
            var e = pool[i];
            if (e.Content.ToString() != content) continue;
            if (newCount <= 0) { pool.RemoveAt(i); return; }
            e.Count = newCount; pool[i] = e; return;
        }
        if (newCount > 0) pool.Add(new BagEntryState { Content = content, Count = newCount });
    }

    public void RequestRemoveEntry(string content) => RequestSetEntryCount(content, 0);

    // ==================================================================
    // Draw
    // ==================================================================

    public void RequestDraw(BagKind kind, System.Action<string> onContentReady)
    {
        if (!IsOnline)
        {
            string content = DrawOffline(kind);
            if (!string.IsNullOrEmpty(content)) onContentReady?.Invoke(content);
            return;
        }

        if (IsServer)
        {
            string content = DrawServerSide(kind);
            if (!string.IsNullOrEmpty(content)) onContentReady?.Invoke(content);
        }
        else
        {
            _pendingDrawKind = kind;
            PendingDrawCallback = onContentReady;
            RequestDrawServerRpc(kind);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestDrawServerRpc(BagKind kind, RpcParams rpcParams = default)
    {
        if (!IsServer) return;
        string content = DrawServerSide(kind);
        ulong sender = rpcParams.Receive.SenderClientId;
        var target = new ClientRpcParams
        {
            Send = new ClientRpcSendParams { TargetClientIds = new[] { sender } }
        };
        if (string.IsNullOrEmpty(content)) DrawResultClientRpc(false, string.Empty, target);
        else DrawResultClientRpc(true, content, target);
    }

    [ClientRpc]
    private void DrawResultClientRpc(bool success, string content, ClientRpcParams rpcParams = default)
    {
        if (success && PendingDrawCallback != null) PendingDrawCallback(content);
        PendingDrawCallback = null;
    }

    private string DrawServerSide(BagKind kind)
    {
        var pool = GetNetworkPool(kind);
        int total = 0;
        foreach (var e in pool) total += e.Count;
        if (total <= 0) return null;

        int roll = UnityEngine.Random.Range(0, total);
        for (int i = 0; i < pool.Count; i++)
        {
            var entry = pool[i];
            if (roll < entry.Count)
            {
                string content = entry.Content.ToString();
                entry.Count--;
                if (entry.Count <= 0) pool.RemoveAt(i);
                else pool[i] = entry;
                return content;
            }
            roll -= entry.Count;
        }
        return null;
    }

    private string DrawOffline(BagKind kind)
    {
        var pool = GetOfflinePool(kind);
        int total = 0;
        foreach (var e in pool) total += e.Count;
        if (total <= 0) return null;

        int roll = UnityEngine.Random.Range(0, total);
        for (int i = 0; i < pool.Count; i++)
        {
            var entry = pool[i];
            if (roll < entry.Count)
            {
                string content = entry.Content.ToString();
                entry.Count--;
                if (entry.Count <= 0) pool.RemoveAt(i);
                else pool[i] = entry;
                return content;
            }
            roll -= entry.Count;
        }
        return null;
    }

    // ==================================================================
    // Return to bag
    // ==================================================================

    // Infer which bag to return to based on whether the content is a monster.
    private BagKind KindForContent(string content) =>
        MonsterRegistry.IsMonster(content) ? BagKind.Monster : BagKind.Regular;

    public void RequestReturnToBag(string content)
        => RequestReturnToBag(KindForContent(content), content);

    public void RequestReturnToBag(BagKind kind, string content)
    {
        if (string.IsNullOrEmpty(content)) return;
        if (!IsOnline) { ReturnOffline(kind, content); return; }
        if (IsServer) ReturnServerSide(kind, content);
        else RequestReturnToBagServerRpc(kind, content);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestReturnToBagServerRpc(BagKind kind, string content)
    {
        if (!IsServer) return;
        ReturnServerSide(kind, content);
    }

    private void ReturnServerSide(BagKind kind, string content)
    {
        var pool = GetNetworkPool(kind);
        for (int i = 0; i < pool.Count; i++)
        {
            var entry = pool[i];
            if (entry.Content.ToString() == content) { entry.Count++; pool[i] = entry; return; }
        }
        pool.Add(new BagEntryState { Content = content, Count = 1 });
    }

    private void ReturnOffline(BagKind kind, string content)
    {
        var pool = GetOfflinePool(kind);
        for (int i = 0; i < pool.Count; i++)
        {
            var entry = pool[i];
            if (entry.Content.ToString() == content) { entry.Count++; pool[i] = entry; return; }
        }
        pool.Add(new BagEntryState { Content = content, Count = 1 });
    }

    // ==================================================================
    // Reset
    // ==================================================================

    public void RequestReset()
    {
        if (!IsOnline)
        {
            ResetOffline(BagKind.Regular);
            ResetOffline(BagKind.Monster);
            return;
        }
        if (IsServer) RequestResetServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestResetServerRpc(RpcParams rpcParams = default)
    {
        if (!IsServer) return;
        ResetServerSide(BagKind.Regular);
        ResetServerSide(BagKind.Monster);
        ResetHandBagBallsClientRpc();
    }

    [ClientRpc]
    private void ResetHandBagBallsClientRpc() { }

    private void ResetServerSide(BagKind kind)
    {
        var pool = GetNetworkPool(kind);
        pool.Clear();
        var def = ActiveDefinition(kind);
        if (def == null) return;
        foreach (var e in def.entries)
        {
            if (e == null || string.IsNullOrEmpty(e.content) || e.count <= 0) continue;
            pool.Add(new BagEntryState { Content = e.content, Count = e.count });
        }
    }

    private void ResetOffline(BagKind kind)
    {
        var pool = GetOfflinePool(kind);
        pool.Clear();

        bool intentionallyEmpty = PlayerPrefs.GetInt(
            kind == BagKind.Regular ? "RegularBagEmpty" : "MonsterBagEmpty", 0) != 0;
        if (intentionallyEmpty) return;

        string customId = kind == BagKind.Regular ? _regularCustomBagId : _monsterCustomBagId;
        if (!string.IsNullOrEmpty(customId))
        {
            var customBag = CustomBagLibraryStore.Find(customId);
            if (customBag != null && customBag.kind == kind)
            {
                foreach (var entry in customBag.entries)
                    if (entry != null && !string.IsNullOrEmpty(entry.content) && entry.count > 0)
                        pool.Add(new BagEntryState { Content = entry.content, Count = entry.count });
                return;
            }

            if (kind == BagKind.Regular) _regularCustomBagId = "";
            else _monsterCustomBagId = "";
            PlayerPrefs.DeleteKey(kind == BagKind.Regular ? "RegularCustomBagId" : "MonsterCustomBagId");
            PlayerPrefs.Save();
        }

        var def = ActiveDefinition(kind);
        if (def == null) return;
        foreach (var e in def.entries)
        {
            if (e == null || string.IsNullOrEmpty(e.content) || e.count <= 0) continue;
            pool.Add(new BagEntryState { Content = e.content, Count = e.count });
        }
    }

    public BagDefinition ActiveDefinition(BagKind kind)
    {
        var lib = kind == BagKind.Regular ? library : monsterLibrary;
        if (lib == null) return null;
        return lib.Get(GetActiveIndex(kind));
    }

    // ==================================================================
    // Editor
    // ==================================================================

#if UNITY_EDITOR
    internal void SaveActiveDefinitionFromPool()
    {
        var def = ActiveDefinition(ActiveDrawBag);
        if (def == null) return;
        def.entries.Clear();
        var pool = IsOnline ? (IEnumerable<BagEntryState>)GetNetworkPool(ActiveDrawBag) : GetOfflinePool(ActiveDrawBag);
        foreach (var e in pool)
            def.entries.Add(new BagDefinition.Entry { content = e.Content.ToString(), count = e.Count });
        UnityEditor.EditorUtility.SetDirty(def);
        UnityEditor.AssetDatabase.SaveAssets();
    }
#endif
}