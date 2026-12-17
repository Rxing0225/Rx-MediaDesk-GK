using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;

namespace RxMedia {
 public partial class Desk {
    static readonly string[] providerNames={"DeepSeek","OpenAI 兼容","OpenAI 官方","Anthropic","Google Gemini","Ollama","LM Studio"};
    static readonly string[] urls={"https://api.deepseek.com","https://api.openai.com/v1","https://api.openai.com/v1","https://api.anthropic.com/v1","https://generativelanguage.googleapis.com/v1beta","http://127.0.0.1:11434","http://127.0.0.1:1234/v1"};
    static string Normalize(string address){return address.Trim().TrimEnd('/');}
    static bool NumberField(TextBox field,out double value){
        value=0;
        return string.IsNullOrWhiteSpace(field.Text)||(double.TryParse(field.Text,out value)&&value>=0&&!double.IsNaN(value)&&!double.IsInfinity(value));
    }
    Sheet ProviderWindow(Window owner,Provider original,bool copy=false){
        var x=original??new Provider();bool fresh=original==null||copy;
        string targetId=copy?Guid.NewGuid().ToString("N"):x.Id;
        bool saved=!fresh&&x.Secret!="";
        var s=new Sheet(owner,copy?"复制模型服务":fresh?"添加模型服务":"编辑模型服务",copy?"地址与模型已复制。请自行填写密钥。":"先确认服务地址，再填密钥或选择模型。",608);
        s.Height=712;
        var cancel=new CancellationTokenSource();s.Closed+=(a,b)=>cancel.Cancel();
        var quick=Add(s.Body,M(new WrapPanel(),0,5));
        int index=Math.Max(0,Array.IndexOf(Wire.Protocols,x.Protocol));
        s.Label("服务与协议");
        var serviceRow=Add(s.Body,GridOf("1.25*,*"));
        var protocol=A11y(Add(serviceRow,Pick(Wire.Protocols,index)),"API 协议","protocol");
        var name=A11y(M(Field(serviceRow,copy?x.Name+" 副本":x.Name),9),"服务名称","providerName");Grid.SetColumn(name,1);
        s.Label("API 地址");
        var address=A11y(Field(s.Body,x.Endpoint,38,850),"API 地址","endpoint");
        Add(s.Body,M(Para("官方示例  https://api.openai.com/v1     本机网关  http://127.0.0.1:3065/v1",12,Sub),0,5));
        s.Label("API 密钥");
        var keyRow=Add(s.Body,GridOf("*,Auto"));
        var keyHost=Add(keyRow,GridOf());var pad=Add(keyHost,Box(null,"White",10,Line));
        var pass=A11y(new PasswordBox{Height=37,Background=C("Transparent"),BorderThickness=new Thickness(0),Padding=new Thickness(11,7,11,5),MaxLength=4096},"API 密钥","apiKey");
        pad.Child=pass;
        var plain=A11y(Add(keyHost,new TextBox{Visibility=Visibility.Collapsed,MaxLength=4096}),"新输入的 API 密钥","newKey");
        var keyHint=Add(keyHost,M(Txt(saved?"已保存  ••••••••     留空不修改":"请输入此地址对应的密钥",13,Sub),12,0,10));keyHint.IsHitTestVisible=false;
        bool revealing=false,sync=false;
        Button eye=null;
        eye=Add(keyRow,M(Small("显示",()=>{
            revealing=!revealing;sync=true;
            if(revealing)plain.Text=pass.Password;else plain.Clear();
            plain.Visibility=revealing?Visibility.Visible:Visibility.Collapsed;
            pass.Visibility=revealing?Visibility.Collapsed:Visibility.Visible;
            eye.Content=revealing?"隐藏":"显示";AutomationProperties.SetName(eye,revealing?"隐藏新密钥":"显示新密钥");sync=false;
            if(revealing){plain.Focus();plain.CaretIndex=plain.Text.Length;}else pass.Focus();
        }),6),1);
        eye.ToolTip="仅显示本次输入的密钥，已保存的密钥不会回显。";
        AutomationProperties.SetName(eye,"显示新密钥");
        var keyHelp=Add(s.Body,M(Para("",12,Sub),0,4));
        s.Label("模型 ID");
        var pickRow=Add(s.Body,GridOf("*,Auto"));
        var model=A11y(Field(pickRow,x.Model,38,420),"模型 ID，输入搜索或手动指定","modelId");
        var choices=Add(s.Body,M(Stack(),0,4));
        var fetchInfo=Add(choices,Para("",12,Sub));var suggested=Add(choices,new WrapPanel());
        var manual=Add(choices,Para("",12,"#995904"));
        var testInfo=Add(s.Body,M(Para("",12,Sub),0,4));
        var extra=Stack();var advanced=More(s.Body,"高级选项",extra);
        var fast=Check(extra,"本机 DeepSeek V4 优先快速回答（需网关支持）",x.FastLocal);
        Action showFast=()=>fast.Visibility=(string)protocol.SelectedItem=="OpenAI Chat Completions"&&Studio.Has(model.Text.Trim(),@"^deepseek-v4(?:[.\-]|$)")&&Studio.Has(address.Text,@"^https?://(localhost|127\.0\.0\.1|\[::1\])([:/]|$)")?Visibility.Visible:Visibility.Collapsed;
        showFast();model.TextChanged+=(a,b)=>showFast();address.TextChanged+=(a,b)=>showFast();protocol.SelectionChanged+=(a,b)=>showFast();
        Add(extra,M(Txt("模型显示名（可选）",13,Sub),0,10,0,5));
        var alias=A11y(Field(extra,x.Alias),"模型显示名");
        var conf=Add(extra,M(GridOf("*,*,1.4*","Auto,Auto"),0,13));
        string[] labels={"超时（秒）","重试次数","输出上限（Token）"};
        var nums=new List<TextBox>();
        for(int i=0;i<3;i++){
            Add(conf,M(Txt(labels[i],12,Sub),0,0,0,4),i);
            var t=A11y(M(Field(conf,i==0?x.Timeout.ToString():i==1?x.Retry.ToString():x.Limit>0?x.Limit.ToString():""),0,0,6),labels[i]);
            Grid.SetRow(t,1);Grid.SetColumn(t,i);nums.Add(t);
        }
        Add(extra,M(Para("输出上限留空跟随模型默认。Anthropic 接口要求指定上限，留空时使用 4096。",12),0,5));
        var fallback=state.Providers.Where(p=>p.Id!=targetId).ToList();
        Add(extra,M(Txt("请求失败时使用",13,Sub),0,11,0,5));
        var backup=A11y(Add(extra,Pick(new object[]{"不切换模型"}.Concat(fallback),copy?0:fallback.FindIndex(p=>p.Id==x.Backup)+1)),"备用服务");
        Add(extra,M(Para("每百万 Token 的单价，可选。输入 / 输出",12),0,10,0,4));
        var rates=Add(extra,GridOf("*,*"));
        var rateIn=A11y(Field(rates,x.HasRates?x.InputRate.ToString():""),"输入单价");
        var rateOut=A11y(M(Field(rates,x.HasRates?x.OutputRate.ToString():""),6),"输出单价");Grid.SetColumn(rateOut,1);
        var estimate=Add(extra,M(Para("",12,Sub),0,5));
        Action estimateNow=()=>{
            double a,b;
            bool valid=NumberField(rateIn,out a);valid=NumberField(rateOut,out b)&&valid;
            estimate.Text=!valid?"请填写非负数字。":rateIn.Text.Trim()==""||rateOut.Text.Trim()==""?"未填写完整单价，不估算费用。实际计费以服务方为准。":
                "按当前单价估算  "+(copy?0:(a*x.InTokens+b*x.OutTokens)/1000000).ToString("0.0000")+"，不含独立检索。";
        };
        rateIn.TextChanged+=(a,b)=>estimateNow();rateOut.TextChanged+=(a,b)=>estimateNow();estimateNow();
        if(!fresh)Add(extra,M(Para("累计输入 "+x.InTokens+"、输出 "+x.OutTokens+" Token，独立检索或阅读 "+x.SearchCount+" 次。",12),0,4));
        Add(extra,M(Para("密钥使用 Windows DPAPI 加密，仅本机当前用户可解密。复制服务不会复制密钥。",12),0,5));
        Add(s.Body,M(Para("测试连接会向当前模型发出一次短请求，可能产生少量费用。",12),0,6));
        var defaultCheck=state.Providers.Count>0&&state.DefaultId!=targetId?Check(s.Body,"保存后设为默认模型",false):null;
        var originalModels=x.Models??new List<string>();
        var available=new List<string>(originalModels);
        bool fetched=false,selecting=false,running=false,expandModels=false;
        string binding=Normalize(x.Endpoint),typedAt="",checkedAt=fresh?"":x.LastCheck,checkNote=fresh?"":x.CheckSummary;
        bool checkOk=!fresh&&x.CheckOk;int latency=copy?0:x.CheckMs;int revision=0;
        Func<bool> outdated=()=>pass.Password.Length>0?typedAt!=Normalize(address.Text):saved&&binding!=Normalize(address.Text);
        Func<bool> isLocal=()=>{Uri u;return Uri.TryCreate(address.Text.Trim(),UriKind.Absolute,out u)&&u.IsLoopback;};
        Action updateKey=()=>{
            bool warning=outdated();
            keyHelp.Text=warning?"地址已变更，请为新地址重新填写密钥。原密钥不会发往新地址。":isLocal()?"仅限本机地址。本机服务明确无需鉴权时可留空。":"密钥由 Windows DPAPI 加密，仅本机当前用户可解密。";
            keyHelp.Foreground=C(warning?"#C42D38":Sub);pad.BorderBrush=C(warning?"#DF4851":Line);
            keyHint.Text=saved&&!warning?"已保存  ••••••••     留空不修改":isLocal()&&!saved?"本机服务可选":"请输入此地址对应的密钥";
            keyHint.Visibility=pass.Password.Length==0?Visibility.Visible:Visibility.Collapsed;
        };
        advanced.Expanded+=(sender,args)=>s.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>{if(s.IsVisible){s.UpdateLayout();s.View.ScrollToVerticalOffset(Math.Max(0,s.View.VerticalOffset+advanced.TranslatePoint(new Point(),s.View).Y-6));}}));
        Action invalidate=()=>{
            revision++;checkedAt="";latency=0;checkNote="";checkOk=false;
            s.Fail("");testInfo.Text="";testInfo.Visibility=Visibility.Collapsed;
        };
        Action listModels=null;
        listModels=()=>{
            suggested.Children.Clear();
            bool selected=available.Contains(model.Text.Trim(),StringComparer.Ordinal);
            string filter=model.Text.Trim();
            if(fetched){
                fetchInfo.Text="当前凭据可见 "+available.Count+" 个模型，点击选用或在上方输入名称筛选。";
                var filtered=available.Where(m=>selected||filter==""||m.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0).OrderByDescending(m=>m==filter).Take(expandModels?120:6).ToList();
                foreach(string value in filtered){
                    string id=value;bool on=id==filter;
                    var chip=Add(suggested,M(Btn(Studio.Cut(id,32),()=>{selecting=true;model.Text=id;selecting=false;listModels();model.Focus();model.CaretIndex=id.Length;},on?Blue:Pale,on?"White":Blue,id),0,4,6,0));
                    chip.FontSize=12;chip.Padding=new Thickness(10,4,10,4);chip.MinHeight=29;
                }
                if(available.Count>6&&filtered.Count>=6)Add(suggested,M(Small(expandModels?"收起":"展开更多",()=>{expandModels=!expandModels;listModels();}),0,5));
            }else fetchInfo.Text="";
            bool unmatched=fetched&&filter!=""&&!selected;
            manual.Text="不在已获取列表中，仍可保存。";manual.Visibility=unmatched?Visibility.Visible:Visibility.Collapsed;
            choices.Visibility=fetched?Visibility.Visible:Visibility.Collapsed;
        };
        Action showOptions=()=>{
            s.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>{
                if(!s.IsVisible||!fetched)return;
                s.UpdateLayout();
                var top=pickRow.TranslatePoint(new Point(),s.View).Y;
                s.View.ScrollToVerticalOffset(Math.Max(0,s.View.VerticalOffset+top-38));
            }));
        };
        Action resetModels=()=>{fetched=false;available.Clear();listModels();};
        plain.TextChanged+=(a,b)=>{if(!sync&&revealing)pass.Password=plain.Text;};
        pass.PasswordChanged+=(a,b)=>{
            typedAt=Normalize(address.Text);invalidate();updateKey();resetModels();
        };
        address.TextChanged+=(a,b)=>{invalidate();updateKey();resetModels();};
        model.TextChanged+=(a,b)=>{invalidate();if(!selecting)listModels();};
        int old=index;
        protocol.SelectionChanged+=(a,b)=>{
            int i=protocol.SelectedIndex;if(i<0)return;
            if(name.Text.Trim()==""||name.Text==providerNames[old]||name.Text==Wire.Protocols[old]||name.Text=="本机网关")name.Text=providerNames[i];
            if(Normalize(address.Text)==urls[old]||address.Text.Trim()==""||i==0)address.Text=urls[i];
            old=i;invalidate();resetModels();updateKey();
        };
        Action<int,string,string> preset=(i,url,title)=>{
            protocol.SelectedIndex=i;name.Text=title;address.Text=url;updateKey();
        };
        Add(quick,M(Soft("本机网关",()=>preset(1,"http://127.0.0.1:3065/v1","本机网关")),0,0,7));
        Add(quick,M(Soft("DeepSeek",()=>preset(0,urls[0],"DeepSeek")),0,0,7));
        Add(quick,Soft("OpenAI 官方",()=>preset(1,urls[1],"OpenAI 官方")));
        updateKey();listModels();testInfo.Visibility=Visibility.Collapsed;
        Action<Control,string> fail=(field,msg)=>{s.Fail(msg);s.Aim(field);};
        Func<bool,Provider> read=need=>{
            var p=new Provider{FastLocal=fast.IsChecked==true,Id=targetId,Name=name.Text.Trim(),Protocol=(string)protocol.SelectedItem,Endpoint=Normalize(address.Text),Model=model.Text.Trim(),Alias=alias.Text.Trim(),
                InTokens=copy?0:x.InTokens,OutTokens=copy?0:x.OutTokens,SearchCount=copy?0:x.SearchCount,Backup=backup.SelectedIndex<=0?"":fallback[backup.SelectedIndex-1].Id,
                LastCheck=checkedAt,CheckOk=checkOk,CheckMs=latency,CheckSummary=checkNote};
            if(p.Name==""){fail(name,"请为服务填写一个名称。");return null;}
            try{Wire.Url(p,"models");}catch(Exception e){fail(address,e.Message);return null;}
            if(outdated()){fail(revealing?(Control)plain:pass,"地址已变更，为避免把旧密钥发送给其他服务，请重新填写密钥。");return null;}
            if(pass.Password.Trim()!="")p.SetKey(pass.Password.Trim());
            else if(saved&&binding==p.Endpoint)p.Secret=x.Secret;
            if(p.Secret==""&&!isLocal()){fail(revealing?(Control)plain:pass,"请在 API 密钥栏填写当前服务的密钥。");return null;}
            if(need&&p.Model==""){fail(model,"请先选择或输入模型 ID。");return null;}
            if(!int.TryParse(nums[0].Text,out p.Timeout)||p.Timeout<5||p.Timeout>600||!int.TryParse(nums[1].Text,out p.Retry)||p.Retry<0||p.Retry>3||
              (nums[2].Text.Trim()!=""&&(!int.TryParse(nums[2].Text,out p.Limit)||p.Limit<1||p.Limit>4000000))){
                advanced.IsExpanded=true;fail(nums[0],"超时 5–600 秒，重试 0–3 次，输出上限留空或填写正整数。");return null;
            }
            if(!NumberField(rateIn,out p.InputRate)||!NumberField(rateOut,out p.OutputRate)){
                advanced.IsExpanded=true;fail(rateIn,"请填写有效的单价或留空。");return null;
            }
            p.HasRates=rateIn.Text.Trim()!=""&&rateOut.Text.Trim()!="";
            p.Models=available.Concat(new[]{p.Model}).Where(t=>t.Length>0).Distinct().ToList();return p;
        };

        Button fetch=null,test=null;
        Action<bool> probe=async send=>{
            if(running)return;
            var watch=Stopwatch.StartNew();int current=revision;
            try{
                var service=read(send);if(service==null)return;
                running=true;fetch.IsEnabled=false;test.IsEnabled=false;
                s.Fail("");testInfo.Text=send?"正在向当前模型发送短请求…":"正在读取模型列表…";
                testInfo.Foreground=C(Sub);testInfo.Visibility=Visibility.Visible;
                if(send){
                    s.Success("测试中，正在等待模型响应…");
                    await Wire.TestModel(service,cancel.Token);
                    if(current!=revision||cancel.IsCancellationRequested)return;
                    checkedAt=Studio.Stamp();latency=(int)watch.ElapsedMilliseconds;checkNote="请求成功";checkOk=true;
                    testInfo.Text="连接正常   ·   "+latency+" ms   ·   "+checkedAt;testInfo.Foreground=C(Green);s.Success(testInfo.Text);testInfo.Visibility=Visibility.Collapsed;
                }else{
                    var results=await Wire.Models(service,cancel.Token);
                    if(current!=revision||cancel.IsCancellationRequested)return;
                    available=results;fetched=true;expandModels=false;
                    selecting=true;if(!available.Contains(model.Text.Trim()))model.Text=available[0];selecting=false;
                    listModels();testInfo.Visibility=Visibility.Collapsed;
                    showOptions();
                }
            }catch(OperationCanceledException){}catch(Exception err){
                if(cancel.IsCancellationRequested||revision!=current)return;
                if(send){checkedAt=Studio.Stamp();latency=(int)watch.ElapsedMilliseconds;checkOk=false;checkNote="未通过";}
                s.Fail(err.Message);testInfo.Visibility=Visibility.Collapsed;
            }finally{running=false;fetch.IsEnabled=true;test.IsEnabled=true;}
        };
        fetch=Add(pickRow,M(Soft("获取可用模型",()=>probe(false)),8),1);
        test=Add(s.Buttons,Soft("测试连接",()=>probe(true)));test.HorizontalAlignment=HorizontalAlignment.Left;
        test.ToolTip="用短请求测试当前模型，可能产生少量费用。";
        if(!fresh){
            Add(extra,M(Btn("移除服务",()=>{
                int routes=Studio.Jobs.Count(k=>state.For(k)==original);
                int back=state.Providers.Count(y=>y.Backup==x.Id);
                if(MessageBox.Show(s,"「"+x.Name+"」正在用于 "+routes+" 个任务，同时担任 "+back+" 个服务的备用模型。\n移除后，关联任务将回到默认服务。确认移除此配置和密钥？","移除模型服务",MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
                var originalList=state.Providers.ToList();var previousId=state.DefaultId;
                var backups=state.Providers.ToDictionary(i=>i.Id,i=>i.Backup);
                var priorRoutes=state.Routes.ToList();
                state.Providers.Remove(original);
                foreach(var alt in state.Providers.Where(p=>p.Backup==x.Id))alt.Backup="";
                foreach(var k in state.Routes.Where(pair=>pair.Value==x.Id).Select(pair=>pair.Key).ToList())state.Routes.Remove(k);
                if(state.DefaultId==x.Id)state.DefaultId=state.Providers.Select(y=>y.Id).FirstOrDefault()??"";
                if(SaveConfig()){savedMessage="已移除服务";s.Close();}else{
                    state.DefaultId=previousId;state.Providers=originalList;
                    foreach(var service in state.Providers)service.Backup=backups[service.Id];
                    state.Routes=priorRoutes.ToDictionary(v=>v.Key,v=>v.Value);s.Fail("保存失败，已保留原服务与分配。");
                }
            },"Transparent","#C43738"),0,8)).HorizontalAlignment=HorizontalAlignment.Left;
        }
        s.ActionBar("保存",()=>{
            if(running){s.Fail("正在检查服务，完成后再保存。");return;}
            try{
                var p=read(true);if(p==null)return;
                var oldDefault=state.DefaultId;
                if(fresh)state.Providers.Add(p);else state.Providers[state.Providers.IndexOf(original)]=p;
                if(state.DefaultId==""||defaultCheck!=null&&defaultCheck.IsChecked==true)state.DefaultId=p.Id;
                if(!SaveConfig()){
                    if(fresh)state.Providers.Remove(p);else state.Providers[state.Providers.IndexOf(p)]=original;
                    state.DefaultId=oldDefault;s.Fail("保存失败，请核对目录是否可写。");return;
                }
                savedMessage=state.DefaultId==p.Id?"已保存并设为默认":"已保存，可到「任务模型」指定用途";
                s.Close();
            }catch(Exception ex){s.Fail(Studio.Cut(ex.Message,140));}
        });
        return s;
    }
 }
}
