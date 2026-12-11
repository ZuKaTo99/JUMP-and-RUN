using System;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    // Isolated native-window tests prepare transparent windows before they become visible.
    // Normal play leaves this unset.
    internal static class GameWindowHooks
    {
        internal static Action<Form> BeforeShow { get; set; }
        internal static bool IsRepeatedKey(Message message)
        {
            return (message.Msg == 0x0100 || message.Msg == 0x0104)
                && (message.LParam.ToInt64() & 0x40000000L) != 0;
        }
    }
}
