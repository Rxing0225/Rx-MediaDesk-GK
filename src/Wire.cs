using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using Obj=System.Collections.Generic.Dictionary<string,object>;
namespace RxMedia {
 public class Wire {
#if TEST
    public static Func<string,string,object> Stub;
#endif
    public static readonly string[] Protocols={"DeepSeek","OpenAI Chat Completions","OpenAI Responses","Anthropic Messages","Google Gemini","Ollama","LM Studio"};
    static readonly HttpClient http=NewClient();
    static HttpClient NewClient(){

        var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate};
        return new HttpClient(handler){Timeout=System.Threading.Timeout.InfiniteTimeSpan,MaxResponseContentBufferSize=12582912};
    }
    public static object Get(object root,params string[] path){
        foreach(string key in path){
            var obj=root as Obj;int n;var list=root as IList;
            if(obj!=null){if(!obj.TryGetValue(key,out root))return null;}
            else if(list!=null&&int.TryParse(key,out n)&&n<list.Count)root=list[n];else return null;
        }
        return root;
    }
    public static string Str(object root,params string[] path){return (Get(root,path)??"").ToString();}
    public static IEnumerable<object> Seq(object data){return (data as object[])??new object[0];}
    static long Number(object root,params string[] path){long n;return long.TryParse(Str(root,path),out n)?n:0;}
    public static string Url(Provider p,string suffix){
        Uri u;
        if(!Uri.TryCreate(p.Endpoint.Trim(),UriKind.Absolute,out u)||!(u.Scheme=="https"||u.Scheme=="http"&&u.IsLoopback)||u.UserInfo!=""||u.Query!=""||u.Fragment!="")
            throw new InvalidDataException("请填写 HTTPS 接口地址，本机服务可使用 http://127.0.0.1:端口。");
        if(p.Protocol=="DeepSeek"&&!p.Official())throw new InvalidDataException("DeepSeek 官方模式只连接 api.deepseek.com。其他服务请选择兼容协议。");
        var root=p.Official()?"https://api.deepseek.com":u.AbsoluteUri.TrimEnd('/');
        return root+"/"+suffix.TrimStart('/');
    }
    public static string Explain(int code,string body,string key){
        string brief=code==400?"参数不兼容，请核对协议和模型 ID。":code==401?"密钥无效或已过期，请重新填写。":code==403?"该密钥没有所需的访问权限。":code==404?"找不到接口或模型，请核对地址前缀、协议和模型 ID。":code==402?"请检查服务账户余额。":code==429?"请求过于频繁或额度已用尽。":code>=500?"网关或模型服务暂时不可用。":"请核对接口设置。";
        string detail="";
        try{
            var obj=Studio.Json().DeserializeObject(body);
            detail=Str(obj,"error","message");
            if(string.IsNullOrWhiteSpace(detail))detail=Str(obj,"message");
            if(!string.IsNullOrEmpty(key))detail=detail.Replace(key,"••••");
            detail=Studio.Cut(Studio.Clean(Regex.Replace(detail,@"\s+"," ")),100);
        }catch{}
        return "HTTP "+code+" · "+brief+(detail==""?"":"  "+detail);
    }
    static async Task<object> Request(Provider p,string path,object body,CancellationToken ct,bool once=false){
        string url=Url(p,path),key=p.Key();
        if(p.Official()&&key=="")throw new InvalidDataException("先在模型设置中填写 DeepSeek API Key。");
        string json=body==null?null:Studio.Json().Serialize(body);
#if TEST
        if(Stub!=null)return Stub(url,json);
#endif
        for(int i=0;;i++){
            using(var m=new HttpRequestMessage(body==null?HttpMethod.Get:HttpMethod.Post,url))
            using(var token=CancellationTokenSource.CreateLinkedTokenSource(ct)){
                token.CancelAfter(TimeSpan.FromSeconds(Math.Max(5,Math.Min(600,p.Timeout))));
                if(key!=""){
                    if(p.Protocol=="Anthropic Messages")m.Headers.Add("x-api-key",key);
                    else if(p.Protocol=="Google Gemini")m.Headers.Add("x-goog-api-key",key);
                    else m.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
                }
                if(p.Protocol=="Anthropic Messages")m.Headers.Add("anthropic-version","2023-06-01");
                if(body!=null)m.Content=new StringContent(json,Encoding.UTF8,"application/json");
                try{
                    using(var res=await http.SendAsync(m,token.Token).ConfigureAwait(false)){
                        int code=(int)res.StatusCode;
                        if(!once&&i<Math.Min(3,p.Retry)&&(code==429||code==503||code==502)){
                            await Task.Delay(1000*(i+1),ct).ConfigureAwait(false);continue;
                        }
                        var text=await res.Content.ReadAsStringAsync().ConfigureAwait(false);
                        if(!res.IsSuccessStatusCode)throw new IOException(Explain(code,text,key));
                        try{return Studio.Json().DeserializeObject(text);}catch{throw new IOException("接口没有返回有效的 JSON。");}
                    }
                }catch(OperationCanceledException){if(ct.IsCancellationRequested)throw;throw new IOException("模型服务响应超时。");}
                catch(HttpRequestException error){
                    for(Exception cause=error;cause!=null;cause=cause.InnerException){
                        var web=cause as WebException;
                        if(cause is System.Security.Authentication.AuthenticationException||web!=null&&(web.Status==WebExceptionStatus.TrustFailure||web.Status==WebExceptionStatus.SecureChannelFailure))
                            throw new IOException("证书或 TLS 验证失败，请核对域名、系统时间与服务端证书。");
                    }
                    throw new IOException(new Uri(url).IsLoopback?"本机模型网关没有响应（端口 "+new Uri(url).Port+"）。先启动网关，等服务就绪后点「重试」。无需重填密钥。":"无法访问接口，请核对域名和网络连接。");
                }
            }
        }
    }
    public static async Task<List<string>> Models(Provider p,CancellationToken ct){
        bool google=p.Protocol=="Google Gemini",ollama=p.Protocol=="Ollama";
        var obj=await Request(p,ollama?"api/tags":"models",null,ct);
        var values=Seq(Get(obj,google||ollama?"models":"data")).Select(x=>Str(x,google||ollama?"name":"id").Replace("models/","")).Where(s=>s!="").Distinct().ToList();
        if(values.Count==0)throw new IOException("没有返回模型列表，可手动输入模型 ID。");
        return values;
    }
    public static SourceItem Item(object r){
        string url=Studio.Public(Str(r,"url"));if(url=="")return null;
        string date=Str(r,"date")+Str(r,"published_at");DateTimeOffset dt;
        return new SourceItem{Title=Studio.Cut(Str(r,"title")==""?url:Str(r,"title"),180),Url=url,Source=new Uri(url).Host,Found=Studio.Stamp(),Seen=Studio.Stamp(),
          Date=DateTimeOffset.TryParse(date,out dt)?dt.LocalDateTime.ToString("yyyy-MM-dd HH:mm"):"",
          Summary=Studio.Cut(Str(r,"summary")+Str(r,"snippet")+Str(r,"content"),520)};
    }
    public static async Task<List<SourceItem>> Query(Provider p,string q,bool page,CancellationToken ct){
        if(!p.Official())throw new InvalidOperationException("结构化检索需要 DeepSeek 官方接口。");
        string url=Studio.Public(q);
        if(page&&url=="")throw new InvalidDataException("未检测到有效公开网址。");
        object req=page?(object)new{url=url}:new{query=Studio.Cut(q,450),count=20,need_content=false};
        var res=await Request(p,"v1/tools/"+(page?"fetch":"search"),req,ct,true);
        if(page){
            if(Str(res,"content")=="")return new List<SourceItem>();
            var row=(Obj)res;row["url"]=url;
            var item=Item(row);item.Summary=Studio.Cut(Str(res,"content"),6500);p.SearchCount++;
            return new List<SourceItem>{item};
        }
        var hits=Seq(Get(res,"results")).Select(Item).Where(x=>x!=null).ToList();
        if(hits.Count>0)p.SearchCount++;return hits;
    }
    static void Citations(object node,List<SourceItem> items,int depth=0){
        if(node==null||depth>13||items.Count>=35)return;
        var obj=node as Obj;
        if(obj!=null){
            if(obj.ContainsKey("url")){
                var item=Item(obj);
                if(item!=null&&!items.Any(x=>x.Url==item.Url))items.Add(item);
            }
            foreach(var v in obj.Values)Citations(v,items,depth+1);
        }else foreach(var v in Seq(node))Citations(v,items,depth+1);
    }
    public static Task<string> TestModel(Provider p,CancellationToken ct){
        var copy=Studio.Json().Deserialize<Provider>(Studio.Json().Serialize(p));
        copy.Limit=copy.Protocol=="OpenAI Responses"?16:1;
        copy.Retry=0;copy.Timeout=Math.Min(30,p.Timeout);
        return Ask(copy,"Reply OK","OK",false,new List<SourceItem>(),ct,null,true);
    }
    static string TextParts(object seq){return string.Join("\n",Seq(seq).Select(x=>Str(x,"text")).Where(t=>t.Length>0));}
    public static async Task<string> Ask(Provider p,string rule,string input,bool web,List<SourceItem> refs,CancellationToken ct,List<string> frames=null,bool test=false,bool quick=false){
        string path="chat/completions",model=p.Model;string protocol=p.Protocol;
        bool vision=frames!=null&&frames.Count>0;
        var req=new Obj{{"model",model},{"stream",false}};
        var content=new List<object>();
        if(protocol=="Google Gemini"){
            path="models/"+Uri.EscapeDataString(model)+":generateContent";
            content.Add(new{text=input});if(vision)content.AddRange(frames.Select(f=>(object)new{inlineData=new{mimeType="image/jpeg",data=f}}));
            req=new Obj{{"systemInstruction",new{parts=new[]{new{text=rule}}}},{"contents",new[]{new{role="user",parts=content}}},{"generationConfig",new{maxOutputTokens=p.Limit}}};
        }else if(protocol=="Anthropic Messages"){
            path="messages";req["system"]=rule;req["max_tokens"]=p.Limit;
            content.Add(new{type="text",text=input});if(vision)content.AddRange(frames.Select(f=>(object)new{type="image",source=new{type="base64",media_type="image/jpeg",data=f}}));
            req["messages"]=new[]{new{role="user",content=content}};
        }else if(protocol=="OpenAI Responses"){
            path="responses";req["instructions"]=rule;req["max_output_tokens"]=p.Limit;
            content.Add(new{type="input_text",text=input});if(vision)content.AddRange(frames.Select(f=>(object)new{type="input_image",image_url="data:image/jpeg;base64,"+f}));
            req["input"]=new[]{new{role="user",content=content}};
        }else if(protocol=="Ollama"){
            path="api/chat";req["options"]=new{num_predict=p.Limit};
            req["messages"]=new object[]{new{role="system",content=rule},new{role="user",content=input,images=frames??new List<string>()}};
        }else{
            req["max_tokens"]=p.Limit;
            content.Add(new{type="text",text=input});if(vision)content.AddRange(frames.Select(f=>(object)new{type="image_url",image_url=new{url="data:image/jpeg;base64,"+f}}));
            req["messages"]=new object[]{new{role="system",content=rule},new{role="user",content=vision?(object)content:input}};
            if((p.FastLocal||quick)&&protocol=="OpenAI Chat Completions"&&Studio.Has(model,@"^deepseek-v4(?:[.\-]|$)")&&new Uri(p.Endpoint).IsLoopback)
                req["thinking"]=new{type="disabled"};
            if(p.Official()){
                req["thinking"]=new{type="disabled"};
                if(web&&!vision)req["tools"]=new[]{new{type="deepseek_web_search"},new{type="deepseek_read_url"}};
            }
        }
        if(p.Limit==0){
            if(protocol=="Anthropic Messages")req["max_tokens"]=4096;
            else{req.Remove("max_tokens");req.Remove("max_output_tokens");req.Remove("generationConfig");req.Remove("options");}
        }
        var res=await Request(p,path,req,ct,test);
        if(Get(res,"error")!=null)throw new IOException(Explain(400,Studio.Json().Serialize(res),p.Key()));
        if(test){
            bool valid=Get(res,"choices","0")!=null||Get(res,"candidates","0")!=null||Get(res,"message","content")!=null||Get(res,"content","0")!=null||Get(res,"output")!=null;
            if(!valid)throw new IOException("连接成功，但响应与所选协议不匹配。");
            return "OK";
        }
        string answer=Str(res,"choices","0","message","content");
        if(protocol=="Anthropic Messages")answer=TextParts(Get(res,"content"));
        if(protocol=="Google Gemini")answer=TextParts(Get(res,"candidates","0","content","parts"));
        if(protocol=="OpenAI Responses")answer=string.Join("\n",Seq(Get(res,"output")).Where(x=>Str(x,"type")=="message").Select(x=>TextParts(Get(x,"content"))));
        if(protocol=="Ollama")answer=Str(res,"message","content");
        p.InTokens+=Number(res,"usage","prompt_tokens")+Number(res,"usage","input_tokens")+Number(res,"prompt_eval_count")+Number(res,"usageMetadata","promptTokenCount");
        p.OutTokens+=Number(res,"usage","completion_tokens")+Number(res,"usage","output_tokens")+Number(res,"eval_count")+Number(res,"usageMetadata","candidatesTokenCount");
        if(web&&p.Official())Citations(Get(res,"choices","0","message","server_tool_calls"),refs);
        bool cutoff=Str(res,"choices","0","finish_reason")=="length"||Str(res,"stop_reason")=="max_tokens"||Str(res,"status")=="incomplete"||Str(res,"candidates","0","finishReason")=="MAX_TOKENS";
        if(string.IsNullOrWhiteSpace(answer))throw new IOException(cutoff?"模型已达到输出上限，未返回正文。请在「设置 → 模型服务 → 高级选项」提高输出上限，或把需求分成两步后重试。":"模型没有返回正文。可先缩短需求，或检查模型 ID 和输出上限后重试。");
        if(cutoff)answer+="\n\n（本次输出被截断，请提高输出上限或缩短需求。）";
        return Studio.Clean(Studio.Cut(answer.Trim(),26000));
    }
 }
}
