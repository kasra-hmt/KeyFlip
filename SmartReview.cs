using System;
using System.Drawing;
using System.Windows.Forms;

namespace KeyFlip {
internal sealed class SmartReview:Form {
    readonly WordReport report;readonly DataGridView grid;
    readonly TextBox preview;readonly Label total,context;readonly Button apply;
    internal bool Copied;
    internal SmartReview(WordReport report,string scope,bool copyOnly){
        this.report=report;
        Text="KeyFlip  |  بازبینی اصلاح هوشمند";Font=new Font("Segoe UI",10);StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.Dpi;MinimumSize=new Size(500,400);ClientSize=new Size(700,520);
        RightToLeft=RightToLeft.Yes;RightToLeftLayout=true;ShowInTaskbar=true;Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Shown+=(s,e)=>{TopMost=true;Activate();BeginInvoke((Action)(()=>{TopMost=false;}));};
        var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(14),ColumnCount=1,RowCount=7};Controls.Add(root);
        foreach(float n in new float[]{32,30,-58,30,26,-42,46})root.RowStyles.Add(new RowStyle(n<0?SizeType.Percent:SizeType.Absolute,Math.Abs(n)));
        root.Controls.Add(LabelFor(scope),0,0);total=LabelFor("");root.Controls.Add(total,0,1);
        grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,RowHeadersVisible=false,
            SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,BackgroundColor=SystemColors.Window,AutoGenerateColumns=false,VirtualMode=true,EditMode=DataGridViewEditMode.EditOnEnter};
        grid.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText="اعمال",Width=50});
        foreach(var col in new[]{"خط","نوشته‌شده","پیشنهاد","تشخیص"})grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=col,ReadOnly=true,SortMode=DataGridViewColumnSortMode.NotSortable,AutoSizeMode=col=="خط"?DataGridViewAutoSizeColumnMode.None:DataGridViewAutoSizeColumnMode.Fill,Width=48});
        grid.CellValueNeeded+=(s,e)=>{if(e.RowIndex<0||e.RowIndex>=report.Changes.Count)return;var c=report.Changes[e.RowIndex];
            switch(e.ColumnIndex){case 0:e.Value=c.Use;break;case 1:e.Value=c.Line;break;case 2:e.Value=c.Original;break;case 3:e.Value=c.Replacement;break;case 4:e.Value=c.Strong?"پیشنهاد قوی":(c.Rank<=1500?"واژهٔ کوتاه":"نیاز به بررسی");break;}};
        grid.CellValuePushed+=(s,e)=>{if(e.ColumnIndex==0&&e.RowIndex>=0){report.Changes[e.RowIndex].Use=Convert.ToBoolean(e.Value);RefreshResult();}};
        grid.CurrentCellDirtyStateChanged+=(s,e)=>{if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
        grid.RowCount=report.Changes.Count;root.Controls.Add(grid,0,2);
        context=LabelFor("");root.Controls.Add(context,0,3);grid.SelectionChanged+=(s,e)=>UpdateContext();
        root.Controls.Add(LabelFor("پیش‌نمایش متن پس از اعمال تیک‌ها"),0,4);
        preview=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,BackColor=SystemColors.Window};root.Controls.Add(preview,0,5);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};root.Controls.Add(buttons,0,6);
        apply=new Button{Text="اعمال تغییرها",AutoSize=true,Visible=!copyOnly};
        apply.Click+=(s,e)=>{grid.EndEdit();DialogResult=DialogResult.OK;};buttons.Controls.Add(apply);
        var copy=new Button{Text="کپی نتیجه",AutoSize=true};buttons.Controls.Add(copy);
        copy.Click+=(s,e)=>{try{grid.EndEdit();Clipboard.SetText(report.Apply());Copied=true;DialogResult=DialogResult.Ignore;}catch(Exception){total.Text="کلیپ‌بورد مشغول است؛ دوباره امتحان کن.";}};
        var cancel=new Button{Text="بستن بدون تغییر",AutoSize=true,DialogResult=DialogResult.Cancel};buttons.Controls.Add(cancel);CancelButton=cancel;
        RefreshResult();UpdateContext();
    }
    static Label LabelFor(string text){return new Label{Text=text,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};}
    void RefreshResult(){if(preview==null||apply==null)return;int n=0;foreach(var c in report.Changes)if(c.Use)n++;
        total.Text=report.Changes.Count+" پیشنهاد پیدا شد. "+n+" مورد تیک دارد. تا «اعمال تغییرها» را نزنی متن اصلی عوض نمی‌شود.";
        preview.Text=report.Apply();apply.Enabled=n>0;
    }
    void UpdateContext(){if(context==null||grid.CurrentRow==null)return;int n=grid.CurrentRow.Index;if(n>=0&&n<report.Changes.Count)context.Text="در متن اصلی    "+report.Context(report.Changes[n]);}
}
}
