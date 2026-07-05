namespace ASCOM.DoubleMount.Telescope
{
    partial class SetupDialogForm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(SetupDialogForm));
            this.cmdOK = new System.Windows.Forms.Button();
            this.cmdCancel = new System.Windows.Forms.Button();
            this.label1 = new System.Windows.Forms.Label();
            this.picASCOM = new System.Windows.Forms.PictureBox();
            this.chkTrace = new System.Windows.Forms.CheckBox();
            this.tableLayoutPanel1 = new System.Windows.Forms.TableLayoutPanel();
            this.comboBoxTelescopeDriver1 = new System.Windows.Forms.ComboBox();
            this.comboBoxTelescopeDriver2 = new System.Windows.Forms.ComboBox();
            this.textBoxCoordinates = new System.Windows.Forms.TextBox();
            this.checkBoxUpdateDriver = new System.Windows.Forms.CheckBox();
            this.checkBoxUpdateMounts = new System.Windows.Forms.CheckBox();
            ((System.ComponentModel.ISupportInitialize)(this.picASCOM)).BeginInit();
            this.tableLayoutPanel1.SuspendLayout();
            this.SuspendLayout();
            // 
            // cmdOK
            // 
            this.tableLayoutPanel1.SetColumnSpan(this.cmdOK, 2);
            this.cmdOK.DialogResult = System.Windows.Forms.DialogResult.OK;
            this.cmdOK.Dock = System.Windows.Forms.DockStyle.Fill;
            this.cmdOK.Location = new System.Drawing.Point(304, 187);
            this.cmdOK.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
            this.cmdOK.Name = "cmdOK";
            this.cmdOK.Size = new System.Drawing.Size(97, 29);
            this.cmdOK.TabIndex = 0;
            this.cmdOK.Text = "OK";
            this.cmdOK.UseVisualStyleBackColor = true;
            this.cmdOK.Click += new System.EventHandler(this.CmdOK_Click);
            // 
            // cmdCancel
            // 
            this.tableLayoutPanel1.SetColumnSpan(this.cmdCancel, 2);
            this.cmdCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this.cmdCancel.Dock = System.Windows.Forms.DockStyle.Fill;
            this.cmdCancel.Location = new System.Drawing.Point(304, 226);
            this.cmdCancel.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
            this.cmdCancel.Name = "cmdCancel";
            this.cmdCancel.Size = new System.Drawing.Size(97, 31);
            this.cmdCancel.TabIndex = 1;
            this.cmdCancel.Text = "Cancel";
            this.cmdCancel.UseVisualStyleBackColor = true;
            this.cmdCancel.Click += new System.EventHandler(this.CmdCancel_Click);
            // 
            // label1
            // 
            this.tableLayoutPanel1.SetColumnSpan(this.label1, 6);
            this.label1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.label1.Font = new System.Drawing.Font("Microsoft Sans Serif", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.label1.Location = new System.Drawing.Point(110, 10);
            this.label1.Margin = new System.Windows.Forms.Padding(10);
            this.label1.Name = "label1";
            this.tableLayoutPanel1.SetRowSpan(this.label1, 2);
            this.label1.Size = new System.Drawing.Size(285, 32);
            this.label1.TabIndex = 2;
            this.label1.Text = "Double mount setup";
            // 
            // picASCOM
            // 
            this.picASCOM.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.picASCOM.Cursor = System.Windows.Forms.Cursors.Hand;
            this.picASCOM.Image = ((System.Drawing.Image)(resources.GetObject("picASCOM.Image")));
            this.picASCOM.Location = new System.Drawing.Point(23192, 545);
            this.picASCOM.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
            this.picASCOM.Name = "picASCOM";
            this.picASCOM.Size = new System.Drawing.Size(48, 56);
            this.picASCOM.SizeMode = System.Windows.Forms.PictureBoxSizeMode.AutoSize;
            this.picASCOM.TabIndex = 3;
            this.picASCOM.TabStop = false;
            this.picASCOM.Click += new System.EventHandler(this.BrowseToAscom);
            this.picASCOM.DoubleClick += new System.EventHandler(this.BrowseToAscom);
            // 
            // chkTrace
            // 
            this.chkTrace.AutoSize = true;
            this.tableLayoutPanel1.SetColumnSpan(this.chkTrace, 2);
            this.chkTrace.Dock = System.Windows.Forms.DockStyle.Fill;
            this.chkTrace.Location = new System.Drawing.Point(54, 187);
            this.chkTrace.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
            this.chkTrace.Name = "chkTrace";
            this.chkTrace.Size = new System.Drawing.Size(92, 29);
            this.chkTrace.TabIndex = 6;
            this.chkTrace.Text = "Trace on";
            this.chkTrace.UseVisualStyleBackColor = true;
            // 
            // tableLayoutPanel1
            // 
            this.tableLayoutPanel1.ColumnCount = 8;
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 12.5F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 12.5F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 12.5F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 12.5F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 12.5F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 12.5F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 12.5F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 12.5F));
            this.tableLayoutPanel1.Controls.Add(this.cmdOK, 6, 7);
            this.tableLayoutPanel1.Controls.Add(this.chkTrace, 1, 7);
            this.tableLayoutPanel1.Controls.Add(this.cmdCancel, 6, 8);
            this.tableLayoutPanel1.Controls.Add(this.label1, 2, 0);
            this.tableLayoutPanel1.Controls.Add(this.comboBoxTelescopeDriver1, 1, 3);
            this.tableLayoutPanel1.Controls.Add(this.comboBoxTelescopeDriver2, 1, 4);
            this.tableLayoutPanel1.Controls.Add(this.textBoxCoordinates, 1, 6);
            this.tableLayoutPanel1.Controls.Add(this.checkBoxUpdateDriver, 1, 8);
            this.tableLayoutPanel1.Controls.Add(this.checkBoxUpdateMounts, 3, 7);
            this.tableLayoutPanel1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tableLayoutPanel1.Location = new System.Drawing.Point(0, 0);
            this.tableLayoutPanel1.Name = "tableLayoutPanel1";
            this.tableLayoutPanel1.RowCount = 9;
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 10F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 10F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 10F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 10F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 10F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 10F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 10F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 15F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 15F));
            this.tableLayoutPanel1.Size = new System.Drawing.Size(405, 262);
            this.tableLayoutPanel1.TabIndex = 8;
            // 
            // comboBoxTelescopeDriver1
            // 
            this.tableLayoutPanel1.SetColumnSpan(this.comboBoxTelescopeDriver1, 6);
            this.comboBoxTelescopeDriver1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.comboBoxTelescopeDriver1.FormattingEnabled = true;
            this.comboBoxTelescopeDriver1.Location = new System.Drawing.Point(53, 81);
            this.comboBoxTelescopeDriver1.Name = "comboBoxTelescopeDriver1";
            this.comboBoxTelescopeDriver1.Size = new System.Drawing.Size(294, 28);
            this.comboBoxTelescopeDriver1.TabIndex = 8;
            // 
            // comboBoxTelescopeDriver2
            // 
            this.tableLayoutPanel1.SetColumnSpan(this.comboBoxTelescopeDriver2, 6);
            this.comboBoxTelescopeDriver2.Dock = System.Windows.Forms.DockStyle.Fill;
            this.comboBoxTelescopeDriver2.FormattingEnabled = true;
            this.comboBoxTelescopeDriver2.Location = new System.Drawing.Point(53, 107);
            this.comboBoxTelescopeDriver2.Name = "comboBoxTelescopeDriver2";
            this.comboBoxTelescopeDriver2.Size = new System.Drawing.Size(294, 28);
            this.comboBoxTelescopeDriver2.TabIndex = 9;
            // 
            // textBoxCoordinates
            // 
            this.tableLayoutPanel1.SetColumnSpan(this.textBoxCoordinates, 6);
            this.textBoxCoordinates.Dock = System.Windows.Forms.DockStyle.Fill;
            this.textBoxCoordinates.Enabled = false;
            this.textBoxCoordinates.Location = new System.Drawing.Point(53, 159);
            this.textBoxCoordinates.Name = "textBoxCoordinates";
            this.textBoxCoordinates.Size = new System.Drawing.Size(294, 26);
            this.textBoxCoordinates.TabIndex = 10;
            // 
            // checkBoxUpdateDriver
            // 
            this.checkBoxUpdateDriver.AutoSize = true;
            this.tableLayoutPanel1.SetColumnSpan(this.checkBoxUpdateDriver, 3);
            this.checkBoxUpdateDriver.Dock = System.Windows.Forms.DockStyle.Fill;
            this.checkBoxUpdateDriver.Location = new System.Drawing.Point(53, 224);
            this.checkBoxUpdateDriver.Name = "checkBoxUpdateDriver";
            this.checkBoxUpdateDriver.Size = new System.Drawing.Size(144, 35);
            this.checkBoxUpdateDriver.TabIndex = 11;
            this.checkBoxUpdateDriver.Text = "Update driver";
            this.checkBoxUpdateDriver.UseVisualStyleBackColor = true;
            // 
            // checkBoxUpdateMounts
            // 
            this.checkBoxUpdateMounts.AutoSize = true;
            this.tableLayoutPanel1.SetColumnSpan(this.checkBoxUpdateMounts, 3);
            this.checkBoxUpdateMounts.Dock = System.Windows.Forms.DockStyle.Fill;
            this.checkBoxUpdateMounts.Location = new System.Drawing.Point(153, 185);
            this.checkBoxUpdateMounts.Name = "checkBoxUpdateMounts";
            this.checkBoxUpdateMounts.Size = new System.Drawing.Size(144, 33);
            this.checkBoxUpdateMounts.TabIndex = 12;
            this.checkBoxUpdateMounts.Text = "Update mount";
            this.checkBoxUpdateMounts.UseVisualStyleBackColor = true;
            // 
            // SetupDialogForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(9F, 20F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(405, 262);
            this.Controls.Add(this.tableLayoutPanel1);
            this.Controls.Add(this.picASCOM);
            this.Font = new System.Drawing.Font("Microsoft Sans Serif", 8F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "SetupDialogForm";
            this.SizeGripStyle = System.Windows.Forms.SizeGripStyle.Hide;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "DoubleMount Setup";
            this.Load += new System.EventHandler(this.SetupDialogForm_Load);
            ((System.ComponentModel.ISupportInitialize)(this.picASCOM)).EndInit();
            this.tableLayoutPanel1.ResumeLayout(false);
            this.tableLayoutPanel1.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.Button cmdOK;
        private System.Windows.Forms.Button cmdCancel;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.PictureBox picASCOM;
        private System.Windows.Forms.CheckBox chkTrace;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel1;
        private System.Windows.Forms.ComboBox comboBoxTelescopeDriver1;
        private System.Windows.Forms.ComboBox comboBoxTelescopeDriver2;
        private System.Windows.Forms.TextBox textBoxCoordinates;
        private System.Windows.Forms.CheckBox checkBoxUpdateDriver;
        private System.Windows.Forms.CheckBox checkBoxUpdateMounts;
    }
}