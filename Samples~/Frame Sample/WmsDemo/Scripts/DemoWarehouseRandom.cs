using Frame.BizKit.WMS.Network;
using Frame.Core.Config;
using NonsensicalKit.Core;
using NonsensicalKit.Core.Service;
using NonsensicalKit.Core.Service.Config;
using NonsensicalKit.DigitalTwin.Warehouse;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Frame.Sample.WmsDemo
{
/// <summary>
/// 离线模式下的库位假数据：随机有货状态写入 WarehouseManager / IOCC「cargoStatus」。
/// 在线模式由 <see cref="TwinPosStatusRequest"/> 接管，本组件跳过灌数。
/// </summary>
public class DemoWarehouseRandom : NonsensicalMono
{
    [SerializeField] private WarehouseManager m_warehouseManager;

    [SerializeField, Range(0f, 1f)]
    [Tooltip("有货概率。与 TwinPosStatusRequest 一样：先 ClearAll，再只打开有货位。")]
    private float m_fillRate = 0.5f;

    [SerializeField, Min(1)]
    [Tooltip("分批写入，避免一次脏块过多导致刷新异常。")]
    private int m_applyChunkSize = 2048;

    private bool _modeReady;

    private void Awake()
    {
        if (m_warehouseManager == null)
        {
            m_warehouseManager = GetComponent<WarehouseManager>();
        }

        ServiceCore.SafeGet<ConfigService>(OnConfigReady);
        StartCoroutine(SetTestState());

        AddHandler<int, Int4[][]>("searchInventoryCargoLocation", SearchInventoryCargoLocation);
    }

    private void OnConfigReady(ConfigService config)
    {
        TwinDataSource.TryInit(config, this);
        _modeReady = true;
    }

    private IEnumerator SetTestState()
    {
        while (!_modeReady || m_warehouseManager == null || m_warehouseManager.Inited == false)
        {
            yield return null;
        }

        if (TwinDataSource.IsOnline)
        {
            Debug.Log($"[{nameof(DemoWarehouseRandom)}] 在线模式，跳过本地假库位数据。", this);
            yield break;
        }

        var size = m_warehouseManager.RuntimeBinSize;
        int levelCount = size.X;
        int columnCount = size.Y;
        int rowCount = size.Z;
        int depthCount = Mathf.Max(1, size.W);

        if (levelCount <= 0 || columnCount <= 0 || rowCount <= 0)
        {
            Debug.LogError(
                $"[{nameof(DemoWarehouseRandom)}] RuntimeBinSize 无效：{size}，跳过假库位数据。",
                this);
            yield break;
        }

        int total = checked(levelCount * columnCount * rowCount * depthCount);
        var allLocations = new Int4[total];
        var allStates = new bool[total];
        var visible = new List<Int4>(Mathf.CeilToInt(total * Mathf.Clamp01(m_fillRate)) + 64);

        int index = 0;
        for (int row = 0; row < rowCount; row++)
        {
            for (int column = 0; column < columnCount; column++)
            {
                for (int level = 0; level < levelCount; level++)
                {
                    bool hasCargo = Random.value < m_fillRate;
                    int occupiedDepth = hasCargo ? Random.Range(0, depthCount) : -1;

                    for (int depth = 0; depth < depthCount; depth++)
                    {
                        var loc = new Int4(level, column, row, depth);
                        bool show = depth == occupiedDepth;
                        allLocations[index] = loc;
                        allStates[index] = show;
                        if (show)
                        {
                            visible.Add(loc);
                        }

                        index++;
                    }
                }
            }
        }

        m_warehouseManager.ClearAllCargo(false);

        int chunk = Mathf.Max(1, m_applyChunkSize);
        for (int offset = 0; offset < visible.Count; offset += chunk)
        {
            int count = Mathf.Min(chunk, visible.Count - offset);
            var locBuffer = new Int4[count];
            var showBuffer = new bool[count];
            for (int i = 0; i < count; i++)
            {
                locBuffer[i] = visible[offset + i];
                showBuffer[i] = true;
            }

            bool isLast = offset + count >= visible.Count;
            m_warehouseManager.SetCargoState(locBuffer, showBuffer, isLast);
            if (!isLast)
            {
                yield return null;
            }
        }

        if (visible.Count == 0)
        {
            m_warehouseManager.ClearAllCargo(true);
        }

        Debug.Log(
            $"[{nameof(DemoWarehouseRandom)}] 离线假库位：层{levelCount} 列{columnCount} 排{rowCount} 深{depthCount}，" +
            $"总格 {total}，有货 {visible.Count}（fillRate={m_fillRate:0.##}）。",
            this);

        IOCC.Set("cargoStatus", (allLocations, allStates));
    }

    private Int4[][] SearchInventoryCargoLocation(int arg)
    {
        var a = IOCC.Get<(Int4[], bool[])>("cargoStatus");
        return BuildBatchLocations(a.Item1, a.Item2, arg, 0.5f);
    }

    private Int4[][] BuildBatchLocations(
        Int4[] locations,
        bool[] cargoStates,
        int batchCount,
        float pickChance)
    {
        var perBatchLocs = new List<Int4>[batchCount];
        for (int b = 0; b < batchCount; b++)
        {
            perBatchLocs[b] = new List<Int4>();
        }

        int cursor = 0;
        for (int i = 0; i < cargoStates.Length; i++)
        {
            if (!cargoStates[i] || Random.value > pickChance)
            {
                continue;
            }

            int batchIndex = cursor % batchCount;
            perBatchLocs[batchIndex].Add(locations[i]);
            cursor++;
        }

        var result = new Int4[batchCount][];
        for (int b = 0; b < batchCount; b++)
        {
            result[b] = perBatchLocs[b].ToArray();
        }

        return result;
    }
}
}
