using System;
using System.Drawing;
using System.Windows.Forms;
using HRM.BLL.Interfaces;
using HRM.Common.DTOs;
using HRM.GUI.Helpers;
using HRM.GUI.Integration;
using System.Linq;

namespace HRM.GUI.Forms.Chat
{
    public partial class frmChatBot : Form
    {
        private readonly IGeminiService _geminiService;
        private readonly IDonNghiPhepService _donNghiPhepService;
        private const string GeneralInstruction = "Bạn là trợ lý của HRM. Hướng dẫn người dùng bằng tiếng Việt. Không tự suy đoán số dư nghỉ phép hoặc dữ liệu nhân sự.";
        private string _systemInstruction = GeneralInstruction;

        public frmChatBot(IGeminiService geminiService, IDonNghiPhepService donNghiPhepService)
        {
            InitializeComponent();
            _geminiService = geminiService;
            _donNghiPhepService = donNghiPhepService;
            pnlHeader.BackColor = HrmTheme.Navy;
            pnlInput.BackColor = HrmTheme.Canvas;
            HrmTheme.StyleButton(btnSend, primary: true);
            txtInput.PlaceholderText = "Nhập câu hỏi về HRM";
            txtInput.AccessibleName = "Câu hỏi";
            txtInput.MaxLength = 2000;
        }

        public async Task SetSessionAsync(UserSessionDTO session)
        {
            AppendMessage("Trợ lý", $"Xin chào {session.HoTen}! Bạn cần hướng dẫn gì trong HRM?", HrmTheme.Blue);
            if (_geminiService is ApiAssistantService) return;
            btnSend.Enabled = false;
            try
            {
                var balance = await _donNghiPhepService.GetSoNgayPhepAsync(session.MaNhanVien, DateTime.UtcNow.AddHours(7).Year);
                if (balance is not null)
                    _systemInstruction = $"{GeneralInstruction} Số ngày phép còn lại của người đang hỏi là {balance.SoNgayConLai}.";
            }
            catch (Exception)
            {
                if (!IsDisposed && !Disposing)
                    AppendMessage("Trợ lý", "Chưa tải được quỹ phép cá nhân. Bạn vẫn có thể hỏi cách sử dụng HRM.", HrmTheme.Muted);
            }
            finally
            {
                if (!IsDisposed && !Disposing) btnSend.Enabled = true;
            }
        }

        private async void btnSend_Click(object? sender, EventArgs e)
        {
            string userMessage = txtInput.Text.Trim();
            if (string.IsNullOrEmpty(userMessage) || !btnSend.Enabled) return;

            // Hiển thị tin nhắn của người dùng
            AppendMessage("Bạn", userMessage, Color.Green);
            txtInput.Clear();
            btnSend.Enabled = false;

            // Hiển thị trạng thái đang xử lý
            AppendMessage("Trợ lý", "Đang suy nghĩ...", Color.Gray);

            string response;
            try { response = await _geminiService.GetResponseAsync(userMessage, _systemInstruction); }
            catch (Exception) { response = "Chưa kết nối được với trợ lý. Bạn có thể gửi lại câu hỏi."; }
            if (IsDisposed || Disposing) return;
            RemoveLastLine();
            AppendMessage("Trợ lý", response, HrmTheme.Blue);
            btnSend.Enabled = true;
            txtInput.Focus();
        }

        private void AppendMessage(string sender, string message, Color color)
        {
            rtbChatHistory.SelectionStart = rtbChatHistory.TextLength;
            rtbChatHistory.SelectionLength = 0;

            rtbChatHistory.SelectionFont = new Font(rtbChatHistory.Font, FontStyle.Bold);
            rtbChatHistory.SelectionColor = color;
            rtbChatHistory.AppendText($"[{DateTime.Now:HH:mm}] {sender}: ");

            rtbChatHistory.SelectionFont = new Font(rtbChatHistory.Font, FontStyle.Regular);
            rtbChatHistory.SelectionColor = Color.Black;
            rtbChatHistory.AppendText($"{message}{Environment.NewLine}{Environment.NewLine}");

            rtbChatHistory.ScrollToCaret();
        }

        private void RemoveLastLine()
        {
            string[] lines = rtbChatHistory.Lines;
            if (lines.Length > 2)
            {
                // Xóa dòng cuối cùng (Đang suy nghĩ...)
                int lastLineStart = rtbChatHistory.GetFirstCharIndexFromLine(lines.Length - 3);
                rtbChatHistory.Select(lastLineStart, rtbChatHistory.TextLength - lastLineStart);
                rtbChatHistory.SelectedText = "";
            }
        }

        private void txtInput_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                btnSend.PerformClick();
                e.SuppressKeyPress = true; // Ngăn tiếng "beep" khi nhấn Enter
            }
        }
    }
}
