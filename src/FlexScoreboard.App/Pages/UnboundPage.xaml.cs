using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FlexScoreboard.Pages;

public sealed partial class UnboundPage : Page
{
    public UnboundPage()
    {
        InitializeComponent();
        var isChuni = App.CurrentGame == GameKind.Chunithm;
        TitleText.Text = "未绑定";
        MessageText.Text = isChuni
            ? "当前登录账号尚未绑定中二节奏数据，或该游戏资料暂时不可用。请在落雪账号中绑定并同步后，再点击「刷新数据」。"
            : "当前登录账号尚未绑定舞萌 DX 数据，或该游戏资料暂时不可用。请在落雪账号中绑定并同步后，再点击「刷新数据」。";
    }

    private void OnBackClick(object sender, RoutedEventArgs e) => App.Window?.NavigateTo("account");
}
