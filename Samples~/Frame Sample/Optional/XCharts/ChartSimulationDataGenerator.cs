using Frame.Core.Config;
using Frame.Core.XCharts;
using NonsensicalKit.Core;
using System.Collections.Generic;
using UnityEngine;

using Random = UnityEngine.Random;

namespace Frame.Sample.XCharts
{
/// <summary>
/// 离线演示：为「关键库存信息」等表格灌入模拟数据。
/// 在线模式由 TodayStockOnlineBinder 等接管，本组件跳过。
/// </summary>
public class ChartSimulationDataGenerator : MockDataProviderBase
{
    protected override void OnMockEnabled()
    {
        XChartSerieBinder[] chartHelpers = GetComponentsInChildren<XChartSerieBinder>();
        foreach (XChartSerieBinder chartHelper in chartHelpers)
        {
            var data = new List<double>
            {
                Random.Range(0, 100),
                Random.Range(0, 100),
                Random.Range(0, 100)
            };
            chartHelper.UpdateYData(0, data);
        }

        var data2 = new List<List<string>>
        {
            new List<string> { "物料名称", "料号", "货位占用", "实时库存", "库存占比" },
            new List<string> { "晶圆", "LH1254520145sdsdsdsdsd", "500", "1200", "100" },
            new List<string> { "晶圆", "LH1254520145sdsdsdsdsd", "500", "1200", "100" },
            new List<string> { "晶圆", "LH1254520145sdsdsdsdsd", "500", "1200", "100" },
            new List<string> { "晶圆", "LH1254520145sdsdsdsdsd", "500", "1200", "100" },
            new List<string> { "晶圆", "LH1254520145sdsdsdsdsd", "500", "1200", "100" },
            new List<string> { "晶圆", "LH1254520145sdsdsdsdsd", "500", "1200", "100" },
            new List<string> { "晶圆", "LH1254520145sdsdsdsdsd", "500", "1200", "100" },
            new List<string> { "晶圆", "LH1254520145sdsdsdsdsd", "500", "1200", "100" },
            new List<string> { "晶圆", "LH1254520145sdsdsdsdsd", "500", "1200", "100" },
            new List<string> { "晶圆", "LH1254520145sdsdsdsdsd", "500", "1200", "100" },
        };
        IOCC.PublishWithID("showTable", "关键库存信息", data2, true);
    }
}
}
