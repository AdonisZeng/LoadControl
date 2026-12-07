#nullable enable

namespace LoadControl;

partial class Form1
{
    private System.ComponentModel.IContainer? components = null;

    private System.Windows.Forms.GroupBox grpLink = new();
    private System.Windows.Forms.Label lblMode = new();
    private System.Windows.Forms.ComboBox cmbMode = new();
    private System.Windows.Forms.Label lblPort = new();
    private System.Windows.Forms.ComboBox cmbPort = new();
    private System.Windows.Forms.Label lblBaud = new();
    private System.Windows.Forms.ComboBox cmbBaud = new();
    private System.Windows.Forms.Label lblAddress = new();
    private System.Windows.Forms.NumericUpDown nudAddress = new();
    private System.Windows.Forms.Label lblChannel = new();
    private System.Windows.Forms.ComboBox cmbChannel = new();
    private System.Windows.Forms.Button btnConnect = new();
    private System.Windows.Forms.Button btnDisconnect = new();

    private System.Windows.Forms.GroupBox grpOutput = new();
    private System.Windows.Forms.GroupBox gsTarget = new();
    private System.Windows.Forms.GroupBox gsStep = new();
    private System.Windows.Forms.GroupBox gsAction = new();
    private System.Windows.Forms.Label lblTargetTitle = new();
    private System.Windows.Forms.NumericUpDown nudTarget = new();
    private System.Windows.Forms.Label lblAppliedCaption = new();
    private System.Windows.Forms.Label lblAppliedValue = new();
    private System.Windows.Forms.Label lblActualCaption = new();
    private System.Windows.Forms.Label lblActualValue = new();
    private System.Windows.Forms.Label lblKeyHelp = new();
    private System.Windows.Forms.Label lblCtrlStepCaption = new();
    private System.Windows.Forms.NumericUpDown nudCtrlStep = new();
    private System.Windows.Forms.Label lblKeyStepCaption = new();
    private System.Windows.Forms.NumericUpDown nudKeyStep = new();
    private System.Windows.Forms.Label lblRampCaption = new();
    private System.Windows.Forms.NumericUpDown nudRamp = new();
    private System.Windows.Forms.Label lblFullScaleCaption = new();
    private System.Windows.Forms.NumericUpDown nudFullScale = new();
    private System.Windows.Forms.Label lblStepInfo = new();
    private System.Windows.Forms.Button btnZero = new();
    private System.Windows.Forms.Button btnFullScale = new();
    private System.Windows.Forms.Button btnApplyNow = new();
    private System.Windows.Forms.CheckBox chkVerify = new();
    private System.Windows.Forms.Label lblHint = new();

    private System.Windows.Forms.GroupBox grpTrace = new();
    private BufferedListView lvTrace = new();
    private System.Windows.Forms.ColumnHeader colTraceTime = new();
    private System.Windows.Forms.ColumnHeader colTraceDirection = new();
    private System.Windows.Forms.ColumnHeader colTraceFrame = new();
    private System.Windows.Forms.ColumnHeader colTraceDetail = new();
    private System.Windows.Forms.CheckBox chkTracePause = new();
    private System.Windows.Forms.Button btnClearTrace = new();

    private System.Windows.Forms.StatusStrip statusStrip = new();
    private System.Windows.Forms.ToolStripStatusLabel lblStatus = new();
    private System.Windows.Forms.ToolStripStatusLabel lblUpdate = new();

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }

        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        this.grpLink.SuspendLayout();
        this.grpOutput.SuspendLayout();
        this.gsTarget.SuspendLayout();
        this.gsStep.SuspendLayout();
        this.gsAction.SuspendLayout();
        this.grpTrace.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)(this.nudAddress)).BeginInit();
        ((System.ComponentModel.ISupportInitialize)(this.nudTarget)).BeginInit();
        ((System.ComponentModel.ISupportInitialize)(this.nudCtrlStep)).BeginInit();
        ((System.ComponentModel.ISupportInitialize)(this.nudKeyStep)).BeginInit();
        ((System.ComponentModel.ISupportInitialize)(this.nudRamp)).BeginInit();
        ((System.ComponentModel.ISupportInitialize)(this.nudFullScale)).BeginInit();
        this.SuspendLayout();

        // ---- 通讯分组 ----
        this.grpLink.Location = new System.Drawing.Point(12, 8);
        this.grpLink.Name = "grpLink";
        this.grpLink.Size = new System.Drawing.Size(956, 92);
        this.grpLink.Text = "通讯";
        this.grpLink.Controls.Add(this.lblMode);
        this.grpLink.Controls.Add(this.cmbMode);
        this.grpLink.Controls.Add(this.lblPort);
        this.grpLink.Controls.Add(this.cmbPort);
        this.grpLink.Controls.Add(this.lblBaud);
        this.grpLink.Controls.Add(this.cmbBaud);
        this.grpLink.Controls.Add(this.lblAddress);
        this.grpLink.Controls.Add(this.nudAddress);
        this.grpLink.Controls.Add(this.lblChannel);
        this.grpLink.Controls.Add(this.cmbChannel);
        this.grpLink.Controls.Add(this.btnConnect);
        this.grpLink.Controls.Add(this.btnDisconnect);

        this.lblMode.AutoSize = true;
        this.lblMode.Location = new System.Drawing.Point(16, 32);
        this.lblMode.Text = "链路";

        this.cmbMode.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
        this.cmbMode.Items.AddRange(new object[] { "串口", "模拟器" });
        this.cmbMode.Location = new System.Drawing.Point(50, 28);
        this.cmbMode.Size = new System.Drawing.Size(90, 25);
        this.cmbMode.SelectedIndex = 0;

        this.lblPort.AutoSize = true;
        this.lblPort.Location = new System.Drawing.Point(152, 32);
        this.lblPort.Text = "串口";

        this.cmbPort.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
        this.cmbPort.Location = new System.Drawing.Point(186, 28);
        this.cmbPort.Size = new System.Drawing.Size(180, 25);

        this.lblBaud.AutoSize = true;
        this.lblBaud.Location = new System.Drawing.Point(376, 32);
        this.lblBaud.Text = "波特率";

        this.cmbBaud.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
        this.cmbBaud.Items.AddRange(new object[] { "9600", "19200", "38400", "57600", "115200" });
        this.cmbBaud.Location = new System.Drawing.Point(424, 28);
        this.cmbBaud.Size = new System.Drawing.Size(90, 25);
        this.cmbBaud.SelectedIndex = 1;

        this.lblAddress.AutoSize = true;
        this.lblAddress.Location = new System.Drawing.Point(524, 32);
        this.lblAddress.Text = "从机地址";

        this.nudAddress.Location = new System.Drawing.Point(590, 28);
        this.nudAddress.Maximum = new decimal(new int[] { 128, 0, 0, 0 });
        this.nudAddress.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
        this.nudAddress.Size = new System.Drawing.Size(60, 25);
        this.nudAddress.Value = new decimal(new int[] { 1, 0, 0, 0 });

        this.lblChannel.AutoSize = true;
        this.lblChannel.Location = new System.Drawing.Point(660, 32);
        this.lblChannel.Text = "通道";

        this.cmbChannel.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
        this.cmbChannel.Items.AddRange(new object[] { "1", "2" });
        this.cmbChannel.Location = new System.Drawing.Point(694, 28);
        this.cmbChannel.Size = new System.Drawing.Size(60, 25);
        this.cmbChannel.SelectedIndex = 0;

        this.btnConnect.Location = new System.Drawing.Point(764, 26);
        this.btnConnect.Size = new System.Drawing.Size(90, 30);
        this.btnConnect.Text = "连接";

        this.btnDisconnect.Location = new System.Drawing.Point(862, 26);
        this.btnDisconnect.Size = new System.Drawing.Size(90, 30);
        this.btnDisconnect.Text = "断开";
        this.btnDisconnect.Enabled = false;

        // ---- 输出控制分组 ----
        // 外层只承担分区标题，三个子分组各自成行，避免控件在无边界区域里互相挤靠
        this.grpOutput.Location = new System.Drawing.Point(12, 106);
        this.grpOutput.Name = "grpOutput";
        this.grpOutput.Size = new System.Drawing.Size(956, 254);
        this.grpOutput.Text = "输出控制";
        this.grpOutput.Controls.Add(this.gsTarget);
        this.grpOutput.Controls.Add(this.gsStep);
        this.grpOutput.Controls.Add(this.gsAction);
        this.grpOutput.Controls.Add(this.lblKeyHelp);
        this.grpOutput.Controls.Add(this.lblHint);

        // ---- 目标与输出子分组：设定值在左，回读值右对齐，方便一眼比对 ----
        this.gsTarget.Location = new System.Drawing.Point(12, 22);
        this.gsTarget.Name = "gsTarget";
        this.gsTarget.Size = new System.Drawing.Size(932, 60);
        this.gsTarget.Text = "目标与输出";
        this.gsTarget.Controls.Add(this.lblTargetTitle);
        this.gsTarget.Controls.Add(this.nudTarget);
        this.gsTarget.Controls.Add(this.lblAppliedCaption);
        this.gsTarget.Controls.Add(this.lblAppliedValue);
        this.gsTarget.Controls.Add(this.lblActualCaption);
        this.gsTarget.Controls.Add(this.lblActualValue);

        this.lblTargetTitle.AutoSize = true;
        this.lblTargetTitle.Location = new System.Drawing.Point(16, 26);
        this.lblTargetTitle.Text = "目标电流（mA）";

        this.nudTarget.Location = new System.Drawing.Point(112, 16);
        this.nudTarget.Maximum = new decimal(new int[] { 10000, 0, 0, 0 });
        this.nudTarget.Minimum = new decimal(new int[] { 0, 0, 0, 0 });
        this.nudTarget.Size = new System.Drawing.Size(130, 32);
        this.nudTarget.Font = new System.Drawing.Font("Microsoft YaHei UI", 14F, System.Drawing.FontStyle.Bold);
        this.nudTarget.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

        this.lblAppliedCaption.AutoSize = true;
        this.lblAppliedCaption.Location = new System.Drawing.Point(290, 26);
        this.lblAppliedCaption.Text = "已下发";

        this.lblAppliedValue.AutoSize = true;
        this.lblAppliedValue.Location = new System.Drawing.Point(334, 26);
        this.lblAppliedValue.Text = "0 mA";

        this.lblActualCaption.AutoSize = true;
        this.lblActualCaption.Location = new System.Drawing.Point(690, 26);
        this.lblActualCaption.Text = "实际电流";

        this.lblActualValue.AutoSize = true;
        this.lblActualValue.Font = new System.Drawing.Font("Microsoft YaHei UI", 14F, System.Drawing.FontStyle.Bold);
        this.lblActualValue.ForeColor = System.Drawing.Color.DarkGreen;
        this.lblActualValue.Location = new System.Drawing.Point(746, 20);
        this.lblActualValue.Text = "0 mA";

        // ---- 步进与限幅子分组：四个数值参数按行等距排布 ----
        this.gsStep.Location = new System.Drawing.Point(12, 88);
        this.gsStep.Name = "gsStep";
        this.gsStep.Size = new System.Drawing.Size(932, 58);
        this.gsStep.Text = "步进与限幅";
        this.gsStep.Controls.Add(this.lblKeyStepCaption);
        this.gsStep.Controls.Add(this.nudKeyStep);
        this.gsStep.Controls.Add(this.lblCtrlStepCaption);
        this.gsStep.Controls.Add(this.nudCtrlStep);
        this.gsStep.Controls.Add(this.lblRampCaption);
        this.gsStep.Controls.Add(this.nudRamp);
        this.gsStep.Controls.Add(this.lblFullScaleCaption);
        this.gsStep.Controls.Add(this.nudFullScale);
        this.gsStep.Controls.Add(this.lblStepInfo);

        this.lblKeyStepCaption.AutoSize = true;
        this.lblKeyStepCaption.Location = new System.Drawing.Point(16, 26);
        this.lblKeyStepCaption.Text = "按键步进 mA";

        this.nudKeyStep.Location = new System.Drawing.Point(96, 22);
        this.nudKeyStep.Maximum = new decimal(new int[] { 1000, 0, 0, 0 });
        this.nudKeyStep.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
        this.nudKeyStep.Size = new System.Drawing.Size(70, 25);
        this.nudKeyStep.Value = new decimal(new int[] { 1, 0, 0, 0 });

        this.lblCtrlStepCaption.AutoSize = true;
        this.lblCtrlStepCaption.Location = new System.Drawing.Point(186, 26);
        this.lblCtrlStepCaption.Text = "Ctrl 步长（档）";

        this.nudCtrlStep.Location = new System.Drawing.Point(288, 22);
        this.nudCtrlStep.Maximum = new decimal(new int[] { 250, 0, 0, 0 });
        this.nudCtrlStep.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
        this.nudCtrlStep.Size = new System.Drawing.Size(70, 25);
        this.nudCtrlStep.Value = new decimal(new int[] { 10, 0, 0, 0 });

        this.lblRampCaption.AutoSize = true;
        this.lblRampCaption.Location = new System.Drawing.Point(372, 26);
        this.lblRampCaption.Text = "斜坡 (mA/s)";

        this.nudRamp.Location = new System.Drawing.Point(450, 22);
        this.nudRamp.Maximum = new decimal(new int[] { 5000, 0, 0, 0 });
        this.nudRamp.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
        this.nudRamp.Size = new System.Drawing.Size(80, 25);
        this.nudRamp.Value = new decimal(new int[] { 200, 0, 0, 0 });

        this.lblFullScaleCaption.AutoSize = true;
        this.lblFullScaleCaption.Location = new System.Drawing.Point(544, 26);
        this.lblFullScaleCaption.Text = "量程上限 mA";

        this.nudFullScale.Location = new System.Drawing.Point(628, 22);
        this.nudFullScale.Maximum = new decimal(new int[] { 10000, 0, 0, 0 });
        this.nudFullScale.Minimum = new decimal(new int[] { 10, 0, 0, 0 });
        this.nudFullScale.Size = new System.Drawing.Size(80, 25);
        this.nudFullScale.Value = new decimal(new int[] { 500, 0, 0, 0 });

        this.lblStepInfo.AutoSize = true;
        this.lblStepInfo.Location = new System.Drawing.Point(724, 26);
        this.lblStepInfo.Text = "设备最小刻度 2 mA";

        // ---- 快捷操作子分组：按钮与回读校验选项归为一组 ----
        this.gsAction.Location = new System.Drawing.Point(12, 152);
        this.gsAction.Name = "gsAction";
        this.gsAction.Size = new System.Drawing.Size(932, 58);
        this.gsAction.Text = "快捷操作与校验";
        this.gsAction.Controls.Add(this.btnZero);
        this.gsAction.Controls.Add(this.btnFullScale);
        this.gsAction.Controls.Add(this.btnApplyNow);
        this.gsAction.Controls.Add(this.chkVerify);

        this.btnZero.Location = new System.Drawing.Point(16, 20);
        this.btnZero.Size = new System.Drawing.Size(90, 30);
        this.btnZero.Text = "归零";

        this.btnFullScale.Location = new System.Drawing.Point(116, 20);
        this.btnFullScale.Size = new System.Drawing.Size(100, 30);
        this.btnFullScale.Text = "跳至满量程";

        this.btnApplyNow.Location = new System.Drawing.Point(226, 20);
        this.btnApplyNow.Size = new System.Drawing.Size(100, 30);
        this.btnApplyNow.Text = "立即下发";

        this.chkVerify.Checked = true;
        this.chkVerify.Location = new System.Drawing.Point(350, 26);
        this.chkVerify.Size = new System.Drawing.Size(120, 25);
        this.chkVerify.Text = "写后回读校验";

        this.lblKeyHelp.AutoSize = true;
        this.lblKeyHelp.Location = new System.Drawing.Point(16, 216);
        this.lblKeyHelp.Text = "键盘：↑/↓ = ±按键步进　　Ctrl+↑/↓ = ±N 档　　按住 500 ms 后每 100 ms 连发";

        this.lblHint.AutoSize = true;
        this.lblHint.Location = new System.Drawing.Point(16, 234);
        this.lblHint.Text = "方向键按“按键步进”改变目标电流；设备按最小刻度取整下发，实际输出按斜坡逼近目标。";

        // ---- 通讯报文分组 ----
        this.grpTrace.Location = new System.Drawing.Point(12, 366);
        this.grpTrace.Name = "grpTrace";
        this.grpTrace.Size = new System.Drawing.Size(956, 240);
        this.grpTrace.Text = "通讯报文（发送 / 接收）";
        this.grpTrace.Controls.Add(this.lvTrace);
        this.grpTrace.Controls.Add(this.chkTracePause);
        this.grpTrace.Controls.Add(this.btnClearTrace);

        this.lvTrace.Anchor = System.Windows.Forms.AnchorStyles.Top
                            | System.Windows.Forms.AnchorStyles.Bottom
                            | System.Windows.Forms.AnchorStyles.Left
                            | System.Windows.Forms.AnchorStyles.Right;
        this.lvTrace.Font = new System.Drawing.Font("Consolas", 9F);
        this.lvTrace.FullRowSelect = true;
        this.lvTrace.GridLines = true;
        this.lvTrace.HideSelection = false;
        this.lvTrace.Location = new System.Drawing.Point(12, 26);
        this.lvTrace.MultiSelect = false;
        this.lvTrace.Name = "lvTrace";
        this.lvTrace.Size = new System.Drawing.Size(932, 172);
        this.lvTrace.UseCompatibleStateImageBehavior = false;
        this.lvTrace.View = System.Windows.Forms.View.Details;
        this.lvTrace.Columns.AddRange(new System.Windows.Forms.ColumnHeader[]
        {
            this.colTraceTime,
            this.colTraceDirection,
            this.colTraceFrame,
            this.colTraceDetail,
        });

        this.colTraceTime.Text = "时间";
        this.colTraceTime.Width = 96;

        this.colTraceDirection.Text = "方向";
        this.colTraceDirection.Width = 56;

        this.colTraceFrame.Text = "报文（HEX）";
        this.colTraceFrame.Width = 500;

        this.colTraceDetail.Text = "说明";
        this.colTraceDetail.Width = 270;

        this.chkTracePause.AutoSize = true;
        this.chkTracePause.Location = new System.Drawing.Point(12, 208);
        this.chkTracePause.Text = "暂停刷新";

        this.btnClearTrace.Location = new System.Drawing.Point(862, 204);
        this.btnClearTrace.Size = new System.Drawing.Size(82, 28);
        this.btnClearTrace.Text = "清空";

        // ---- 状态栏 ----
        this.statusStrip.Location = new System.Drawing.Point(0, 606);
        this.statusStrip.Name = "statusStrip";
        this.statusStrip.ShowItemToolTips = true;
        this.statusStrip.Size = new System.Drawing.Size(980, 22);
        this.statusStrip.Items.Add(this.lblStatus);
        this.statusStrip.Items.Add(this.lblUpdate);

        this.lblStatus.Name = "lblStatus";
        this.lblStatus.Spring = true;
        this.lblStatus.Text = "未连接。";
        this.lblStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

        this.lblUpdate.Name = "lblUpdate";
        this.lblUpdate.IsLink = true;
        this.lblUpdate.Text = "检查更新";
        this.lblUpdate.ToolTipText = "检查 GitHub 上的新版本";

        // ---- 窗体 ----
        this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
        this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
        this.ClientSize = new System.Drawing.Size(980, 628);
        this.Controls.Add(this.grpLink);
        this.Controls.Add(this.grpOutput);
        this.Controls.Add(this.grpTrace);
        this.Controls.Add(this.statusStrip);
        this.KeyPreview = true;
        this.MaximizeBox = false;
        this.Name = "Form1";
        this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
        this.Text = "LoadControl · CSM 智能电流源上位机";

        this.grpLink.ResumeLayout(false);
        this.grpLink.PerformLayout();
        this.gsTarget.ResumeLayout(false);
        this.gsTarget.PerformLayout();
        this.gsStep.ResumeLayout(false);
        this.gsStep.PerformLayout();
        this.gsAction.ResumeLayout(false);
        this.gsAction.PerformLayout();
        this.grpOutput.ResumeLayout(false);
        this.grpOutput.PerformLayout();
        this.grpTrace.ResumeLayout(false);
        this.grpTrace.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)(this.nudAddress)).EndInit();
        ((System.ComponentModel.ISupportInitialize)(this.nudTarget)).EndInit();
        ((System.ComponentModel.ISupportInitialize)(this.nudCtrlStep)).EndInit();
        ((System.ComponentModel.ISupportInitialize)(this.nudKeyStep)).EndInit();
        ((System.ComponentModel.ISupportInitialize)(this.nudRamp)).EndInit();
        ((System.ComponentModel.ISupportInitialize)(this.nudFullScale)).EndInit();
        this.ResumeLayout(false);
        this.PerformLayout();
    }
}
