const host = 'com.noroliver.ndm';
async function badge(on, error=false) {
  await chrome.action.setBadgeBackgroundColor({color:error?'#b74135':on?'#14715e':'#586779'});
  await chrome.action.setBadgeText({text:error?'!':on?'ON':'OFF'});
  await chrome.action.setTitle({title:error?'NDM devralamadı. Chrome devam eder.':on?'NDM otomatik aktarım açık • Kapatmak için tıkla':'NDM kapalı • Açmak için tıkla'});
}
async function enabled(){return (await chrome.storage.local.get({enabled:true})).enabled}
chrome.runtime.onInstalled.addListener(async()=>{
 await chrome.contextMenus.removeAll();
 chrome.contextMenus.create({id:'send',title:'NDM ile indir',contexts:['link'],targetUrlPatterns:['https://*/*','http://*/*']});
 await badge(await enabled());
});
chrome.runtime.onStartup.addListener(async()=>badge(await enabled()));
chrome.action.onClicked.addListener(async()=>{let on=!(await enabled());await chrome.storage.local.set({enabled:on});await badge(on)});
chrome.contextMenus.onClicked.addListener(async(info,tab)=>{
 if(info.menuItemId!=='send'||tab.incognito)return;
 try{const r=await chrome.runtime.sendNativeMessage(host,{url:info.linkUrl,size:-1,manual:true});await badge(await enabled(),!r.ok)}catch{await badge(await enabled(),true)}
});
async function restore(id){
 const [x]=await chrome.downloads.search({id});
 if(x?.state==='in_progress'&&x.paused)await chrome.downloads.resume(id);
}
chrome.downloads.onCreated.addListener(async item=>{
 const url=item.finalUrl||item.url;
 if(item.incognito||item.byExtensionId||item.paused||item.state!=='in_progress'||!/^https?:\/\//i.test(url)||item.danger!=='safe'||!(await enabled()))return;
 let taken=false,paused=false;
 try{
  await chrome.downloads.pause(item.id);paused=true;
  const [now]=await chrome.downloads.search({id:item.id});
  if(!now?.paused||now.state!=='in_progress'||now.danger!=='safe')return;
  const r=await Promise.race([chrome.runtime.sendNativeMessage(host,{url,size:now.totalBytes||-1,manual:false}),new Promise(resolve=>setTimeout(()=>resolve({ok:false}),24000))]);
  if(r?.ok){await chrome.downloads.cancel(item.id);taken=true;}
 }catch{}finally{
  if(paused&&!taken)await restore(item.id).catch(()=>{});
  if(paused)await badge(await enabled(),!taken);
 }
});
