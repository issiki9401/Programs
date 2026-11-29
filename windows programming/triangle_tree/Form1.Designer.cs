#nullable enable
namespace triangle_tree
{
    partial class Form1
    {
        /// <summary>
        ///  必需的設計工具變數。
        /// </summary>
        private System.ComponentModel.IContainer? components = null;

        /// <summary>
        ///  清除任何使用中的資源。
        /// </summary>
        /// <param name="disposing">如果應該處置 Managed 資源則為 true，否則為 false。</param>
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
        ///  此為設計工具支援所需的方法 - 請勿使用程式碼編輯器修改
        ///  這個方法的內容。
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.SuspendLayout();
            // 
            // Form1
            // 
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
            this.ClientSize = new System.Drawing.Size(1360, 840);
            this.MinimumSize = new System.Drawing.Size(980, 640);
            this.Name = "Form1";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "畢達哥拉斯樹 — Pythagoras Tree Studio";
            this.ResumeLayout(false);
        }

        #endregion
    }
}
