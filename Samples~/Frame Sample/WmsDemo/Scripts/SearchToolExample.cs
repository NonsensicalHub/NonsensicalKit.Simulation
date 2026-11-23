using Cysharp.Threading.Tasks;
using Frame.BizKit.WMS;
using Frame.BizKit.WMS.Network;
using Frame.Core.Config;
using Frame.Core.UI;
using NonsensicalKit.Core;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Frame.Sample.WmsDemo
{
/// <summary>
/// 库存场景：订阅 SearchTool 事件。
/// 在线：通过 <see cref="TwinMaterialSearchRequest"/> 对接物料检索。
/// 离线：Execute <see cref="SearchToolOffline"/> 的 Handler，不持有本地假数据。
/// 温度显示 / 高效盘点由 SearchToolFeatureRouter 处理。
/// </summary>
public class SearchToolExample : NonsensicalMono
{
    public const string ShowDetailLabelsHandler = "ShowDetailLabelsOnGpuPicking";
    public const string HideDetailLabelsHandler = "HideDetailLabels";

    private const string TwinPosStatusKey = "twinPosStatus";

    [SerializeField] [Tooltip("与 BinData / WarehouseManager 一致")]
    private string _warehouseName = "StackerWarehouse";

    [SerializeField]
    private TwinMaterialSearchRequest _materialSearchRequest;

    [SerializeField, Tooltip("与 TwinPosStatusRequest 一致：接口坐标是否 1 基")]
    private bool _oneBasedIndex = true;

    private readonly Dictionary<string, CargoSlotDetailData> _slotByLabel = new();

    private void Awake()
    {
        if (_materialSearchRequest == null)
            _materialSearchRequest = GetComponent<TwinMaterialSearchRequest>();

        Subscribe<string, string>(SearchToolEvent.Search, OnSearch);
        Subscribe<string, string>(SearchToolEvent.SelectResult, OnSelectResult);
        AddHandler<Int4, bool>(ShowDetailLabelsHandler, _warehouseName, ShowDetailLabels);
        AddHandler<bool>(HideDetailLabelsHandler, _warehouseName, HideDetailLabels);
    }

    private void Start()
    {
        Publish(DetailLabelEvent.InitSampleConfig, CargoSlotDetailLabelSchema.CreateDefault());
    }

    private void OnSearch(string searchTypeLabel, string content)
    {
        if (searchTypeLabel == "温度显示" || searchTypeLabel == "高效盘点")
            return;

        OnSearchAsync(searchTypeLabel, content).Forget();
    }

    private async UniTaskVoid OnSearchAsync(string searchTypeLabel, string content)
    {
        _slotByLabel.Clear();

        if (string.IsNullOrWhiteSpace(content))
        {
            Publish(SearchToolEvent.GetSearchResults, new List<string>());
            return;
        }

        if (TwinDataSource.IsOffline)
        {
            PublishOfflineResults(searchTypeLabel, content);
            return;
        }

        if (_materialSearchRequest == null)
        {
            Debug.LogWarning($"{nameof(SearchToolExample)} 缺少 {nameof(TwinMaterialSearchRequest)}", this);
            Publish(SearchToolEvent.GetSearchResults, new List<string>());
            return;
        }

        TwinMaterialSearchRequestBody body = BuildRequestBody(searchTypeLabel, content);
        List<TwinMaterialSearchItem> items = await _materialSearchRequest.SearchAsync(body);
        if (items == null || items.Count == 0)
        {
            Publish(SearchToolEvent.GetSearchResults, new List<string>());
            return;
        }

        var labels = new List<string>(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            TwinMaterialSearchItem item = items[i];
            if (item == null)
                continue;

            string label = FormatResultLabel(item, i);
            if (_slotByLabel.ContainsKey(label))
                label = $"{label} #{i}";

            CargoSlotDetailData slot = CargoSlotDetailData.FromTwinMaterialSearchItem(item);
            slot.WarehouseName = _warehouseName;
            if (TryResolveGridIndex(item, out Int4 grid))
            {
                slot.WarehouseGridIndex = grid;
                slot.HasWarehouseGridIndex = true;
            }

            _slotByLabel[label] = slot;
            labels.Add(label);
        }

        Publish(SearchToolEvent.GetSearchResults, labels);
    }

    private void PublishOfflineResults(string searchTypeLabel, string content)
    {
        List<CargoSlotDetailData> items = Execute<string, string, List<CargoSlotDetailData>>(SearchToolOffline.SearchHandler, searchTypeLabel, content);

        if (items == null || items.Count == 0)
        {
            Publish(SearchToolEvent.GetSearchResults, new List<string>());
            return;
        }

        var labels = new List<string>(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            CargoSlotDetailData slot = items[i];
            if (slot == null)
                continue;

            if (string.IsNullOrEmpty(slot.WarehouseName))
                slot.WarehouseName = _warehouseName;

            string label = FormatResultLabel(slot, i);
            if (_slotByLabel.ContainsKey(label))
                label = $"{label} #{i}";

            _slotByLabel[label] = slot;
            labels.Add(label);
        }

        Publish(SearchToolEvent.GetSearchResults, labels);
    }

    private static TwinMaterialSearchRequestBody BuildRequestBody(string searchTypeLabel, string content)
    {
        var body = new TwinMaterialSearchRequestBody();
        content = content?.Trim() ?? "";

        switch (NormalizeSearchTypeLabel(searchTypeLabel))
        {
            case TwinMaterialSearchKeys.GoodsName:
                body.goods_name = content;
                break;
            case TwinMaterialSearchKeys.OwnerGoodsId:
                body.owner_goods_id = content;
                break;
            case TwinMaterialSearchKeys.GoodsNo:
                body.goods_no = content;
                break;
            case TwinMaterialSearchKeys.PosName:
                body.pos_name = content;
                break;
            case TwinMaterialSearchKeys.InboundDate:
                body.inbound_date = ToInboundDate(content);
                break;
            case TwinMaterialSearchKeys.SearchText:
            default:
                body.search_text = content;
                break;
        }

        return body;
    }

    private static string NormalizeSearchTypeLabel(string label)
    {
        if (string.IsNullOrEmpty(label))
            return TwinMaterialSearchKeys.SearchText;

        switch (label.Trim())
        {
            case TwinMaterialSearchKeys.GoodsName:
                return TwinMaterialSearchKeys.GoodsName;
            case TwinMaterialSearchKeys.OwnerGoodsId:
            case TwinMaterialSearchKeys.OwnerGoodsIdAlias:
                return TwinMaterialSearchKeys.OwnerGoodsId;
            case TwinMaterialSearchKeys.GoodsNo:
                return TwinMaterialSearchKeys.GoodsNo;
            case TwinMaterialSearchKeys.PosName:
            case TwinMaterialSearchKeys.PosNameAlias:
            case "货位号/名称":
                return TwinMaterialSearchKeys.PosName;
            case TwinMaterialSearchKeys.InboundDate:
            case TwinMaterialSearchKeys.InboundDateAlias:
                return TwinMaterialSearchKeys.InboundDate;
            case TwinMaterialSearchKeys.SearchText:
            case "综合检索":
                return TwinMaterialSearchKeys.SearchText;
            default:
                return TwinMaterialSearchKeys.SearchText;
        }
    }

    private static string ToInboundDate(string content)
    {
        if (string.IsNullOrEmpty(content))
            return "";

        string start = content.Split('+')[0].Trim();
        if (start.Length >= 10 &&
            start[4] == '-' && start[7] == '-')
            return start.Substring(0, 10);

        return start;
    }

    private static string FormatResultLabel(TwinMaterialSearchItem item, int index)
    {
        string pos = !string.IsNullOrEmpty(item.pos_no) ? item.pos_no : (item.pos_name ?? "");
        string name = item.goods_name ?? "";
        string label = string.IsNullOrEmpty(name) ? pos : $"{pos} | {name}";
        if (string.IsNullOrEmpty(label))
            label = $"#{index}";
        return label;
    }

    private static string FormatResultLabel(CargoSlotDetailData slot, int index)
    {
        string pos = slot.SlotCode ?? "";
        string name = slot.MaterialName ?? "";
        string label = string.IsNullOrEmpty(name) ? pos : $"{pos} | {name}";
        if (string.IsNullOrEmpty(label))
            label = $"#{index}";
        return label;
    }

    private bool TryResolveGridIndex(TwinMaterialSearchItem item, out Int4 location)
    {
        location = default;
        if (!IOCC.TryGet(TwinPosStatusKey, out List<TwinPosStatusItem> statuses) || statuses == null)
            return false;

        TwinPosStatusItem match = null;
        for (int i = 0; i < statuses.Count; i++)
        {
            TwinPosStatusItem s = statuses[i];
            if (s == null)
                continue;
            if (item.pos_id != 0 && s.pos_id == item.pos_id)
            {
                match = s;
                break;
            }

            if (!string.IsNullOrEmpty(item.pos_no) && s.pos_no == item.pos_no)
            {
                match = s;
                break;
            }
        }

        return match != null && TryBuildLocation(match, out location);
    }

    private bool TryBuildLocation(TwinPosStatusItem item, out Int4 location)
    {
        location = default;
        if (!TryParseIndex(item.layer_no, out int layer) ||
            !TryParseIndex(item.column_no, out int column) ||
            !TryParseIndex(item.row_no, out int row) ||
            !TryParseIndex(item.depth_no, out int depth))
            return false;

        if (_oneBasedIndex)
        {
            layer--;
            column--;
            row--;
            depth--;
        }

        if (layer < 0 || column < 0 || row < 0 || depth < 0)
            return false;

        location = new Int4(layer, column, row, depth);
        return true;
    }

    private static bool TryParseIndex(string value, out int index)
    {
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out index);
    }

    private void OnSelectResult(string _, string selectedLabel)
    {
        if (string.IsNullOrEmpty(selectedLabel) || !_slotByLabel.TryGetValue(selectedLabel, out var slot))
            return;

        Publish(DetailLabelEvent.ShowDetailLabels, CargoSlotDetailData.ToDetailLabelArray(slot));

        if (slot.HasWarehouseGridIndex)
        {
            Execute<Int4, bool>("LocateHighlightBin", slot.WarehouseName, slot.WarehouseGridIndex);
            Publish("cameraFocusInt4", slot.WarehouseGridIndex);
        }
    }

    private bool ShowDetailLabels(Int4 arg)
    {
        if (TwinDataSource.IsOffline)
        {
            ShowOffLineDetailLabels();
            return true;
        }

        TwinPosStatusItem item = Execute<Int4, TwinPosStatusItem>(
            TwinPosStatusRequest.GetCargoInfoByPosHandler, arg);
        CargoSlotDetailData detail = CargoSlotDetailData.FromTwinPosStatusItem(item, arg);
        if (detail == null)
            return HideDetailLabels();

        detail.WarehouseName = _warehouseName;
        Publish(DetailLabelEvent.ShowDetailLabels, CargoSlotDetailData.ToDetailLabelArray(detail));
        return true;
    }

    private bool HideDetailLabels()
    {
        Publish(DetailLabelEvent.HideDetailLabels);
        return true;
    }

    private void ShowOffLineDetailLabels()
    {
        CargoSlotDetailData detail = Execute<CargoSlotDetailData>(SearchToolOffline.RandomDetailHandler);
        if (detail == null)
        {
            HideDetailLabels();
            return;
        }

        Publish(DetailLabelEvent.ShowDetailLabels, CargoSlotDetailData.ToDetailLabelArray(detail));
    }
}
}
