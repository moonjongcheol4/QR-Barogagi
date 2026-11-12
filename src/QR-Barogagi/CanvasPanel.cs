using System.Windows.Forms;

namespace QrBarogagi
{
    /// <summary>
    /// 직접 그리는(Paint) 패널용. 크기가 바뀔 때 전체를 다시 그려서
    /// 이전 테두리가 겹쳐 남는 현상을 막는다.
    /// </summary>
    public class CanvasPanel : Panel
    {
        public CanvasPanel()
        {
            SetStyle(ControlStyles.ResizeRedraw
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint, true);
            UpdateStyles();
        }
    }
}
