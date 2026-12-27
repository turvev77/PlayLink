using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
class Setup : Form {
    TextBox folder;
    Label msg;
    Button install,remove,browse;
    Color accent=Color.FromArgb(86,228,199);
    Label Caption(string text,int x,int y,int w,int h,float size,Color color,bool bold=false){
        var l=new Label{Text=text,Location=new Point(x,y),Size=new Size(w,h),Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),ForeColor=color,UseMnemonic=false};
        Controls.Add(l);return l;
    }
    Button Make(string text,int x,int y,int w,bool primary,EventHandler click){
        var b=new Button{Text=text,Location=new Point(x,y),Size=new Size(w,40),FlatStyle=FlatStyle.Flat,
            BackColor=primary?accent:Color.FromArgb(50,62,78),ForeColor=primary?BackColor:Color.White,
            Font=new Font("Segoe UI",10,FontStyle.Bold),Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;b.Click+=click;Controls.Add(b);return b;
    }
    Setup(){
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(650,430);FormBorderStyle=FormBorderStyle.FixedDialog;
        Text="PlayLink  •  Установка для Windows x64";MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
        BackColor=Color.FromArgb(22,29,39);
        Caption("PLAYLINK     /     GITHUB  RELEASES",28,23,400,24,10,accent,true);
        Caption("Кооператив для People Playground",26,52,615,46,22,Color.White,true);
        Caption("Игра 1.28.81     •     BepInEx 5.4.23.6     •     turvev77/PlayLink",29,106,600,28,10,Color.LightGray);
        Caption("Папка игры в Steam",29,158,590,26,10,Color.White,true);
        folder=new TextBox{Location=new Point(32,192),Width=475,Font=new Font("Segoe UI",11),Text=Package.Find()};
        Controls.Add(folder);
        browse=Make("Обзор…",519,185,101,false,delegate{
            using(var f=new FolderBrowserDialog{Description="Выберите папку с People Playground.exe",ShowNewFolderButton=false,SelectedPath=folder.Text})
                if(f.ShowDialog(this)==DialogResult.OK)folder.Text=f.SelectedPath;
        });
        msg=Caption("Закройте игру. Установщик скачает PlayLink.dll из последнего релиза turvev77/PlayLink и сверит SHA-256. DLL работает с правами пользователя.",29,246,592,95,11,Color.LightGray);
        install=Make("Установить / обновить",387,360,233,true,delegate{Run(false);});
        remove=Make("Удалить только мод",30,360,205,false,delegate{Run(true);});
        FormClosing+=(s,e)=>{if(!folder.Enabled)e.Cancel=true;};
    }
    async void Run(bool uninstall){
        if(uninstall && MessageBox.Show(this,"Удалить PlayLink.dll? Загрузчик BepInEx останется в папке игры.","Удаление мода",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        string path=folder.Text.Trim().Trim('"');
        install.Enabled=remove.Enabled=browse.Enabled=folder.Enabled=false;
        msg.ForeColor=Color.LightGray;msg.Text="Проверяю папку и релиз GitHub…";
        try{msg.Text=await Task.Run(()=>Package.Run(path,uninstall));msg.ForeColor=accent;}
        catch(Exception ex){msg.Text=ex.Message;msg.ForeColor=Color.FromArgb(255,185,132);}
        finally{install.Enabled=remove.Enabled=browse.Enabled=folder.Enabled=true;}
    }
    [STAThread] static void Main(){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Setup());
    }
}



