using LunaTV.AI.Models;

namespace LunaTV.AI.Services;

/// <summary>
/// 内置示例片单。未配置自定义 API 源时兜底使用，保证界面与 AI 流程可以完整走通。
/// 示例条目没有真实片源地址，播放时会提示去配置片源。
/// </summary>
public sealed class DemoMovieSource : IMovieSource
{
    public string DisplayName => "示例片单";

    private static readonly List<Movie> All =
    [
        new() { Id = "demo-0", Title = "在线片段 · HLS 测试", Year = 2025, Rating = 9.9, Genre = "测试", Director = "Luna", Duration = 269, Description = "内置的在线 HLS 样例片源，点击即可验证「检索 → 播放 → 进度落库」整条链路。", Source = "在线 HLS 示例", PlayUrl = "https://vod.360zyx.vip/20250708/7T2xjBRd/index.m3u8" },
        new() { Id = "demo-1", Title = "星际穿越", Year = 2014, Rating = 9.4, Genre = "科幻", Director = "克里斯托弗·诺兰", Duration = 169, Description = "一支探险队穿越虫洞，为人类寻找新的家园。" },        new() { Id = "demo-2", Title = "盗梦空间", Year = 2010, Rating = 9.3, Genre = "科幻", Director = "克里斯托弗·诺兰", Duration = 148, Description = "潜入他人梦境的盗贼，接下最后一次不可能的任务。" },
        new() { Id = "demo-3", Title = "流浪地球2", Year = 2023, Rating = 8.3, Genre = "科幻", Director = "郭帆", Duration = 173, Description = "太阳即将毁灭，人类启动流浪地球计划。" },
        new() { Id = "demo-4", Title = "肖申克的救赎", Year = 1994, Rating = 9.7, Genre = "剧情", Director = "弗兰克·德拉邦特", Duration = 142, Description = "蒙冤入狱的银行家，用二十年换来自由。" },
        new() { Id = "demo-5", Title = "千与千寻", Year = 2001, Rating = 9.4, Genre = "动画", Director = "宫崎骏", Duration = 125, Description = "少女误入神灵世界，在汤屋中学会长大。" },
        new() { Id = "demo-6", Title = "蜘蛛侠：平行宇宙", Year = 2018, Rating = 9.0, Genre = "动画", Director = "鲍勃·佩尔西凯蒂", Duration = 117, Description = "少年迈尔斯成为蜘蛛侠，遇见无数个平行宇宙的自己。" },
        new() { Id = "demo-7", Title = "你好，李焕英", Year = 2021, Rating = 8.8, Genre = "喜剧", Director = "贾玲", Duration = 128, Description = "穿越回 1981 年，和年轻时的母亲成了闺蜜。" },
        new() { Id = "demo-8", Title = "让子弹飞", Year = 2010, Rating = 9.0, Genre = "喜剧", Director = "姜文", Duration = 132, Description = "土匪、县长、恶霸，在鹅城的一场智斗。" },
        new() { Id = "demo-9", Title = "教父", Year = 1972, Rating = 9.3, Genre = "犯罪", Director = "弗朗西斯·科波拉", Duration = 175, Description = "西西里家族在美国的崛起与传承。" },
        new() { Id = "demo-10", Title = "花样年华", Year = 2000, Rating = 8.8, Genre = "爱情", Director = "王家卫", Duration = 98, Description = "六十年代的香港，两个邻居之间克制的暧昧。" },
        new() { Id = "demo-11", Title = "看不见的客人", Year = 2017, Rating = 8.8, Genre = "悬疑", Director = "奥里奥尔·保罗", Duration = 106, Description = "一场密室凶案，一次次被推翻的证词。" },
        new() { Id = "demo-12", Title = "疯狂的石头", Year = 2006, Rating = 8.5, Genre = "喜剧", Director = "宁浩", Duration = 98, Description = "一块翡翠引发的多线追逐。" }
    ];

    public Task<IReadOnlyList<Movie>> SearchAsync(string keyword, CancellationToken ct = default)
    {
        var k = (keyword ?? string.Empty).Trim();
        IEnumerable<Movie> list = All;

        if (k.Length > 0)
        {
            list = All.Where(m =>
                m.Title.Contains(k, StringComparison.OrdinalIgnoreCase) ||
                m.Director.Contains(k, StringComparison.OrdinalIgnoreCase) ||
                m.Genre.Contains(k, StringComparison.OrdinalIgnoreCase) ||
                m.Description.Contains(k, StringComparison.OrdinalIgnoreCase) ||
                m.Year.ToString().Contains(k, StringComparison.Ordinal));
        }

        var result = list.OrderByDescending(m => m.Rating).ToList();
        return Task.FromResult<IReadOnlyList<Movie>>(result);
    }
}
