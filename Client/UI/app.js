'use strict';
const $=s=>document.querySelector(s),panel=$('.screen18'),app=$('#r18ux');
const send=cmd=>window.chrome.webview.postMessage(cmd);
const h=v=>String(v??'—').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const memo=k=>localStorage.getItem(k),save=(k,v)=>localStorage.setItem(k,v);
const langCodes=['id','en','es','pt','bg','ar'];
let localPacks;
let lang=langCodes.includes(memo('lang'))?memo('lang'):'id';
const text=v=>typeof v==='string'?v:v?.[lang]||v?.en||v?.id||'';
const tr=s=>words[s]?.[langCodes.indexOf(lang)-1]||s;
const feed={},times={},s={page:0,photo:Number(memo('photo')??1),league:1,rank:1,section:0,usercat:0,teamcat:0};
let release=null,scan=null,selected=new Set(),game={},status=null,checking=true,busy=false,packages=[],catalog=null,progress=null,notice;
const labels=['Beranda','Laga','Peringkat','Koneksi','Setelan','Unduhan','Aktivitas','Kabar Revived'];
const photos=[['kyiv','45%','Kyiv · 2018'],['real','63%','Madrid · 2018'],['camp','42%','Barcelona · 2018']];
const btn=(a,l,c='minor',dis=false)=>'<button data-act="'+h(a)+'" class="'+c+'" '+(dis?'disabled':'')+'>'+l+'</button>';
const filters=(name,items,cls='filters')=>'<div class="'+cls+'">'+items.map((l,i)=>'<button data-act="'+name+':'+i+'" aria-pressed="'+(s[name]===i)+'">'+h(tr(l))+'</button>').join('')+'</div>';
const row=(a,b,c)=>'<div class="line"><div>'+a+(b?'<p>'+b+'</p>':'')+'</div>'+c+'</div>';
const fmt=v=>Number.isFinite(Date.parse(v))?new Date(v).toLocaleString(lang,{dateStyle:'medium',timeStyle:'short'}):'';
const communityFeeds=new Set(['live','leaderboards','competitions','pvp','vscom']);
const empty=(name,str='Belum ada data')=>'<p class="desc">'+tr(communityFeeds.has(name)&&game.community===false?'Belum tersedia':feed[name]===undefined?'Memuat…':feed[name]===null?'Data belum tersedia':str)+'</p>';
const accountText=key=>accountWords[key]?.[langCodes.indexOf(lang)];
function accountPrompt({step,name}){
 const offer=step==='offer',dialog=document.createElement('dialog');
 dialog.className='matchDialog accountDialog';
 dialog.setAttribute('aria-labelledby','accountHeading');
 dialog.innerHTML='<header><h2 id="accountHeading"></h2></header><p></p><div class="group">'+
  '<button class="minor" autofocus></button><button class="primary"></button></div>';
 dialog.querySelector('h2').textContent=accountText('title');
 dialog.querySelector('p').textContent=offer?accountText('offer'):
  accountText('confirm').replace('{name}',()=> '\u2068'+name+'\u2069');
 const [cancel,accept]=dialog.querySelectorAll('button');
 cancel.textContent=offer?accountText('web'):tr('Batalkan');
 accept.textContent=offer?accountText('title'):accountText('yes');
 dialog.onclick=e=>e.stopPropagation();
 cancel.onclick=()=>dialog.close('no');
 accept.onclick=()=>dialog.close('yes');
 dialog.onclose=()=>{
  dialog.remove();
  send('accountAnswer:'+step+':'+(dialog.returnValue==='yes'?'yes':'no'));
 };
 $('.client').append(dialog);
 dialog.showModal();
}
function toast(v){
 clearTimeout(notice);$('.msg span').textContent=v;$('.msg').hidden=!v;
 if(v)notice=setTimeout(()=>toast(''),7800);
}
function decorate(){
 document.documentElement.lang=lang;
 app.dir=lang==='ar'?'rtl':'ltr';
 for(const b of document.querySelectorAll('.rail18 button')){
  const idx=+b.dataset.go;
  b.hidden=false;
  b.setAttribute('aria-current',idx===s.page?'page':'false');
  b.lastChild.textContent=tr(labels[idx]);
 }
}
const validPair=x=>typeof x?.home==='string'&&typeof x?.away==='string';
const score=v=>Array.isArray(v)&&v.length===2&&v.every(n=>Number.isInteger(n)&&n>=0)?v.join(' – '):'';
const latest=()=>feed.live?.filter(validPair)||[];
function assetSrc(url,kind,id){
 if(Number.isInteger(id)&&id>0)return 'assets/'+kind+'/'+id+'.png';
 const m=typeof url==='string'&&url.match(/assets\/(club|player)\/([0-9]{1,7})\.png$/);
 return m?'assets/'+m[1]+'/'+m[2]+'.png':'';
}
function profileBadge(name,url){
 const match=typeof url==='string'&&url.match(/^(?:\/api\/web\/v1\/|\/)?(assets\/avatar\/[0-9a-fA-F]{32}\.(png|jpg|gif))$/);
 const initial=Array.from(String(name||'').trim())[0]||'';
 return '<span class="badge18 profile18" aria-hidden="true">'+h(initial)+
  (match?'<img alt="" loading="lazy" class="profilePhoto" src="'+h(match[1])+'">':'')+'</span>';
}
panel.addEventListener('load',e=>{
 const img=e.target;
 if(!img.matches('img.profilePhoto'))return;
 const slot=img.parentElement;
 if(img.src.endsWith('.gif')){
  // Canvas draws the GIF's default frame even if another row is playing it.
  const still=document.createElement('canvas');
  still.width=still.height=64;
  const ctx=still.getContext('2d');
  if(!ctx)return;
  const w=img.naturalWidth,h=img.naturalHeight,size=Math.min(w,h);
  ctx.drawImage(img,(w-size)/2,(h-size)/2,size,size,0,0,64,64);
  slot.append(still);
  slot.classList.add('gif18');
  slot.removeAttribute('aria-hidden');
  slot.setAttribute('role','img');
  slot.setAttribute('aria-label',slot.nextElementSibling.textContent);
  slot.tabIndex=0;
 }
 slot.classList.add('loaded18');
},true);
function badge(name,src,isCrest=false){
 return '<span class="badge18'+(isCrest?' crest18':'')+'">'+h(String(name||'').slice(0,1))+(src?'<img class="avatar18" src="'+h(src)+'" alt="" loading="lazy" onerror="this.remove()">':'')+'</span>';
}
function cellWithIcon(label,src,isFace=false){
 return src?'<span class="cell18"><img class="ico18'+(isFace?' face18':'')+'" src="'+h(src)+'" alt="" loading="lazy" onerror="this.remove()"><span>'+h(label)+'</span></span>':h(label);
}
function cleanFeed(key,items){
 if(!Array.isArray(items))return null;
 const checks={
  lobbies:x=>typeof x.name==='string'&&Number.isInteger(x.players)&&Number.isInteger(x.capacity),
  live:validPair,results:validPair,rankings:x=>Number.isInteger(x.rank)&&Number.isFinite(x.points),
  news:x=>typeof text(x.title)==='string'&&text(x.title),
  competitions:x=>typeof x.name==='string'&&['qualifiers','playoffs','results'].every(k=>x[k]==null||Array.isArray(x[k])),
  status:x=>['online','maintenance','offline'].includes(x.state)
 };
 const check=checks[key]||(x=>typeof x.metric==='string'&&typeof x.name==='string'&&Number.isFinite(x.value));
 return items.every(x=>x&&check(x))?items:null;
}
const news=()=>feed.news?.filter(x=>text(x.title)&&(!x.expires||Date.parse(x.expires)>Date.now())).sort((a,b)=>(+b.priority||0)-(+a.priority||0))||[];
const connection=()=>!status?tr('Memeriksa…'):!status.online?tr('Server offline'):!status.gate?tr('Gate offline'):'Online · '+status.ms+' ms';
const pending=()=>game.found?packages.filter(p=>p.pending):[];
const suspended=()=>['paused','retry'].includes(progress?.phase);
function transferButtons(){
 const stage=progress?.phase;
 if(!suspended()&&stage!=='download')return '';
 return btn(suspended()?'resume':'pause',tr(progress.waiting?'Tinjau':stage==='paused'?'Lanjutkan':stage==='retry'?'Coba lagi':'Jeda'),'primary')+btn('cancel',tr('Batalkan'),'download18');
}
function timeLeft(sec){
 const parts=[Math.floor(sec/3600),Math.floor(sec/60)%60,sec%60];
 return parts.slice(parts[0]?0:1).map(n=>String(n).padStart(2,'0')).join(':');
}
function transferBar(){
 const p=progress;
 if(!p)return '';
 if(p.waiting)return '<div class="transfer18"><div><span>'+tr(p.waiting==='conflict'?'Bentrok':'Duplikat')+' · <bdi>'+h(p.id)+'</bdi></span><b>'+tr('Dijeda')+'</b></div></div>';
 const state=tr(p.phase==='install'?'Memasang…':p.phase==='verify'?'Memeriksa…':'Mengunduh');
 const moving=['download','launcher'].includes(p.phase),determinate=moving||suspended();
 const amount=determinate?sizeLabel(p.bytes)+' / '+sizeLabel(p.total)+' · '+p.value+'%':state;
 return '<div class="transfer18"><div><span>'+(p.count>1?p.number+'/'+p.count+' · ':'')+h(p.title)+'</span><b dir="ltr">'+h(amount)+'</b></div>'+
  '<progress aria-label="'+h(state+' '+p.title)+'" max="100" '+(determinate?'value="'+p.value+'"':'')+'></progress>'+
  (moving&&p.rate>0?'<div class="speed18"><small>'+sizeLabel(p.rate)+'/s</small><small>'+tr('Sisa waktu')+' '+timeLeft(p.eta)+'</small></div>':suspended()?'<small>'+tr(p.phase==='paused'?'Dijeda':'Unduhan terhenti')+'</small>':'')+'</div>';
}
function playControls(){
 if(progress&&!suspended())return transferButtons()||btn('wait',tr('Memproses…'),'download18',true);
 const linked=status?.routes===8;
 const ready=linked&&status.online&&status.gate;
 const alternative=game.found?btn('offline','Play Offline','download18'):btn('folder',tr('Pilih folder'),'download18');
 const manage=game.backup?btn('disconnect','Disconnect','download18'):btn('to:3',tr('Koneksi'),'download18');
 if(release?.mandatory)return btn('upgrade','Update Launcher','primary')+alternative+(game.backup?manage:'');
 if(suspended())return transferButtons()+alternative;
 if(linked&&game.found&&ready&&!release?.known)return btn('version',tr(release?'Cek lagi':'Memeriksa…'),'primary',!release)+alternative+manage;
 if(pending().length){
  return btn('required','Update','primary')+alternative+(linked?manage:btn('connect','Connect','download18'));
 }
 if(!linked)return btn('connect','Connect','primary')+alternative;
 if(ready&&game.found&&(catalog===null||!catalog&&game.strict))
  return btn('catalog',tr(catalog===null?'Memeriksa…':'Cek lagi'),'primary',catalog===null)+alternative+manage;
 const main=!game.found?btn('folder',tr('Pilih folder'),'primary'):ready?btn('play','<i class="play18"></i>Play','primary'):btn('offline','Play Offline','primary');
 return main+(ready&&game.found?alternative:'')+manage;
}
function home(){
 const photo=photos[s.photo]||photos[0],live=latest()[0],article=news()[0];
 const todo=pending();
 const dl='<svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3V15M7 10L12 15 17 10 M4 16V20H20V16"/></svg>';
 return '<div class="hero"><div class="shot" style="background-image:var(--'+photo[0]+');background-position:center '+photo[1]+'"></div>'+
 '<button data-go="3" class="signal '+(!status?.online||!status?.gate?'lost':'')+'">'+connection()+'</button>'+
 '<img class="brand18" src="Logo.png" alt="PES 2018 Revived">'+
 (progress&&!(release?.mandatory&&suspended())?transferBar():release?.mandatory?'<div class="patchHint">'+tr('Wajib online')+' · Revived Connect '+h(release.latest)+'</div>':game.found&&status?.routes===8&&release&&!release.known?'<div class="patchHint">'+tr('Versi belum terverifikasi')+'</div>':todo.length?'<div class="patchHint"><strong>'+tr('Wajib online')+'</strong> · '+h(todo[0].title)+(todo.length>1?' +'+(todo.length-1):'')+'</div>':'')+
 '<div class="group">'+playControls()+btn('to:5',dl+tr(progress?'Unduhan':'Unduh patch')+(!todo.length&&catalog&&packages.some(p=>p.update)?' ('+packages.filter(p=>p.update).length+')':''),'download18')+
 '<div class="photos"><button data-act="prev" aria-label="Previous">‹</button><button data-act="next" aria-label="Next">›</button></div></div></div>'+
 '<div class="feed18"><button data-go="7"><span class="micro">'+tr('Kabar Revived')+'</span>'+h(article?text(article.title):tr(feed.news===null?'Data belum tersedia':feed.news?'Belum ada berita':'Memuat…'))+' →</button>'+
 (live?btn('to:1','<span class="liveLabel">LIVE</span><span class="livePair" dir="ltr"><bdi>'+h(live.home)+'</bdi><b>'+h(score(live.score)||'vs')+'</b><bdi>'+h(live.away)+'</bdi></span>','sub18'):btn('to:6',tr('Aktivitas')+' →','sub18'))+'</div>';
}
function board(){
 const card=(a,b,compact=false)=>'<section class="panel18'+(compact?' compact18':'')+'"><h3>'+tr(a)+'</h3><div class="panelBody">'+b+'</div></section>';
 const side=(name,won)=>'<span dir="auto"'+(won?' class="winner"':'')+'>'+h(name)+'</span>';
 const mini=(a,b,c,live=false,winner=0)=>'<div dir="ltr" class="mini18 pair18 '+(live?'live18':'')+'">'+
  side(a,winner>0)+'<b>'+h(b)+'</b>'+side(c,winner<0)+'</div>';
 const top=metric=>{
  const rows=(feed.leaderboards||[]).filter(x=>x.metric===metric&&typeof x.name==='string'&&Number.isFinite(x.value)).sort((a,b)=>metric==='defence'?a.value-b.value:b.value-a.value);
  return rows.slice(0,6).map((x,i)=>{
   const isCrest=metric==='teams',isFace=metric==='scorers'||metric==='assists';
   const src=isCrest?assetSrc(x.image,'club',x.teamId):isFace?assetSrc(x.image,'player',x.playerId):'';
   const detail=isCrest&&/^\s*ID\s+\d+\s*$/i.test(x.detail)?'':x.detail;
   return '<div class="mini18"><span class="rankno">'+(i+1)+'</span>'+(isCrest||isFace?badge(x.name,src,isCrest):profileBadge(x.name,x.avatarUrl))+'<span class="who18">'+h(x.name)+(detail?'<small>'+h(detail)+'</small>':'')+'</span><b>'+x.value+'</b></div>';
  }).join('')||empty('leaderboards')
 };
 const srv=feed.status?.[0];
 const counts=[srv?.onlinePlayers,Number.isInteger(srv?.activeLobbies)?srv.activeLobbies:feed.lobbies?.length,Number.isInteger(srv?.liveMatches)?srv.liveMatches:feed.live?.length,srv?.divisionsPlayers];
 const lobbies=(feed.lobbies||[]).slice(0,5).map(x=>'<div class="mini18"><span>'+h(x.name)+'<small>'+h(x.mode)+(x.locked?' · '+tr('Terkunci'):'')+'</small></span>'+h(x.players)+' / '+h(x.capacity)+'</div>').join('');
 const games=latest().slice(0,5).map(x=>mini(x.home,score(x.score)||'Live',x.away+(Number.isInteger(x.minute)?' · '+x.minute+'′':''),true)).join('');
 const results=(feed.results||[]).filter(validPair).slice(0,6).map(x=>{
  const interrupted=x.status==='interrupted',final=score(x.score);
  let winner=!interrupted&&final?x.score[0]-x.score[1]:0;
  if(!interrupted&&final&&!winner&&score(x.penalties))winner=x.penalties[0]-x.penalties[1];
  const time=Number.isFinite(Date.parse(x.playedAt))?new Date(x.playedAt).toLocaleTimeString(lang,{timeStyle:'short'}):'';
  const detail=[time,x.mode].filter(Boolean).map(h).join(' · ');
  return mini(x.home,interrupted?tr('Terputus'):final||'—',x.away,false,winner)+(detail?'<small class="resultInfo">'+detail+'</small>':'');
 }).join('');
 const hasComm=game.community!==false;
 const metrics=['Pemain online','Lobi aktif','Laga live'];
 if(Number.isInteger(srv?.divisionsPlayers))metrics.push('Divisi Online');
 return '<div class="metrics18">'+metrics.map((l,i)=>'<div><b>'+h(Number.isInteger(counts[i])?counts[i]:'—')+'</b><span>'+tr(l)+'</span></div>').join('')+'</div>'+
 '<div class="dash18'+(hasComm?'':' limited18')+'">'+
 card('Lobi aktif',lobbies||empty('lobbies'),!lobbies)+(hasComm?card('Laga langsung',games?games+btn('to:1',tr('Laga')+' →','footlink'):empty('live'),!games):'')+
 card('Hasil terbaru',results?results+btn('results',tr('Hasil akhir')+' →','footlink'):empty('results'))+
 (hasComm?card('Pengguna',filters('usercat',['Teraktif','Gol','Bertahan'])+top(['active','goals','defence'][s.usercat]))+
 card('Tim & pemain',filters('teamcat',['Terfavorit','Gol','Assist'])+top(['teams','scorers','assists'][s.teamcat])):'')+'</div>'
}
const clubCats=['teamGoals','scorers','assists','wins'];
function ranking(){
 const hasComm=game.community!==false;
 const activeLeague=hasComm?s.league:0;
 const k=['rankings','pvp','vscom'][activeLeague],div=!activeLeague;
 let out=hasComm?filters('league',['Divisi Online','myClub · PvP','myClub · VS COM']):'';
 if(!div)out+=filters('rank',['Gol klub','Pencetak gol','Assist','Kemenangan'],'cats18');
 const list=(feed[k]||[]).filter(x=>div?x.player&&Number.isFinite(x.rank):x.metric===clubCats[s.rank]&&x.name&&Number.isFinite(x.value)).sort((a,b)=>div?a.rank-b.rank:b.value-a.value);
 const cols=div?['Pengguna','Divisi','Poin']:[['Klub','Manajer','Gol'],['Pemain','Klub','Gol'],['Pemain','Klub','Assist'],['Manajer','Klub','Menang']][s.rank];
 out+=list.length?'<table class="stand"><thead><tr><th>#</th>'+cols.map(x=>'<th>'+tr(x)+'</th>').join('')+'</tr></thead><tbody>'+list.map((x,i)=>{
  if(div){
   const csrc=assetSrc(x.clubImage,'club',x.teamId);
   return '<tr><td>'+h(x.rank)+'</td><td><span class="cell18">'+profileBadge(x.player,x.avatarUrl)+'<span>'+cellWithIcon(x.player,csrc,false)+'</span></span></td><td>'+h('D'+x.division)+'</td><td>'+h(x.points)+'</td></tr>';
  }
  const cat=clubCats[s.rank],isFace=cat==='scorers'||cat==='assists',isClub=cat==='teamGoals';
  const mainSrc=isFace?assetSrc(x.image,'player',x.playerId):isClub?assetSrc(x.image,'club',x.teamId):'';
  const subSrc=isFace||cat==='wins'?assetSrc(x.clubImage,'club',x.teamId):'';
  return '<tr><td>'+h(i+1)+'</td><td>'+cellWithIcon(x.name,mainSrc,isFace)+'</td><td>'+cellWithIcon(x.detail,subSrc,false)+'</td><td>'+h(x.value)+'</td></tr>';
 }).join('')+'</tbody></table>':empty(k);
 return out+btn('rankings',tr('Klasemen lengkap')+' ↗')
}
function matchCrest(src){
 return '<span class="crestSlot">'+(src?'<img class="ico18" src="'+h(src)+'" alt="">':'')+'</span>';
}
app.addEventListener('error',e=>{
 if(e.target.matches('.crestSlot img'))e.target.hidden=true;
},true);
function matchSummary(x,live=false){
 const detail=[x.mode,fmt(x.playedAt),x.status==='interrupted'?tr('Terputus'):
  live?(Number.isInteger(x.minute)?x.minute+'′':tr('Berlangsung')):'',score(x.penalties)?'PK '+score(x.penalties):''].filter(Boolean);
 const hl=assetSrc(x.homeLogo,'club',x.homeTeamId),al=assetSrc(x.awayLogo,'club',x.awayTeamId);
 return '<div class="scoreboard18" dir="ltr"><bdi>'+h(x.home)+'</bdi>'+matchCrest(hl)+
  '<strong>'+h(score(x.score)||'vs')+'</strong>'+matchCrest(al)+'<bdi>'+h(x.away)+'</bdi></div>'+
  (detail.length?'<div class="desc">'+detail.map(v=>'<bdi>'+h(v)+'</bdi>').join(' · ')+'</div>':'');
}
function matchGoals(events){
 if(!Array.isArray(events))return [];
 return events.filter(e=>e?.type==='goal'&&e.phase!=='shootout'&&e.shootout!==true&&
  (e.side==='home'||e.side==='away')&&Number.isSafeInteger(e.minute)&&e.minute>=0&&
  (e.added==null||Number.isSafeInteger(e.added)&&e.added>=0))
  .sort((a,b)=>a.minute-b.minute||(a.added||0)-(b.added||0));
}
// Keep the opened result independent of periodic feed redraws.
let renderedResults=[];
function showMatch(i){
 const x=renderedResults[i],goals=matchGoals(x?.events);
 if(!goals.length)return;
 const home=goals.filter(g=>g.side==='home').length;
 const incomplete=score(x.score)&&(home!==x.score[0]||goals.length-home!==x.score[1]);
 const timeline=goals.map(g=>{
  const name=typeof g.player_name==='string'&&g.player_name.trim()||goalLabel[lang];
  const assist=typeof g.assist_name==='string'&&g.assist_name.trim();
  const minute=g.minute+(g.added?'+'+g.added:'')+'′';
  return '<li class="'+g.side+'"><span class="minute18">'+h(minute)+'</span><span class="scorer18">'+
   '<span><bdi>'+h(name)+'</bdi>'+
   (assist?'<span class="assist18" dir="auto">'+tr('Assist')+' · <bdi>'+h(assist)+'</bdi></span>':'')+
   '</span><span aria-hidden="true">⚽︎</span></span></li>';
 }).join('');
 const dialog=document.createElement('dialog');
 dialog.className='matchDialog';
 dialog.setAttribute('aria-labelledby','matchHeading');
 dialog.innerHTML='<header><h2 id="matchHeading">'+tr('Detail laga')+'</h2><button autofocus aria-label="'+h(tr('Tutup'))+'">×</button></header>'+
  '<div class="matchBody"><div class="line match18">'+matchSummary(x)+'</div>'+
  '<h3>'+tr('Linimasa gol')+'</h3>'+(incomplete?'<small>'+tr('Detail gol tidak lengkap')+'</small>':'')+
  '<ol dir="ltr">'+timeline+'</ol></div>';
 $('.client').append(dialog);
 dialog.querySelector('button').onclick=e=>{e.stopPropagation();dialog.close()};
 dialog.onclose=()=>{
  dialog.remove();
  const index=renderedResults.findIndex(r=>r===x||x.id!=null&&r.id===x.id);
  panel.querySelector('[data-act="match:'+index+'"]')?.focus({preventScroll:true});
 };
 dialog.showModal();
}
function matches(){
 const hasComm=game.community!==false;
 const activeSection=hasComm?s.section:2;
 const k=['live','competitions','results'][activeSection];
 renderedResults=activeSection===2?feed.results||[]:[];
 const toolbar=hasComm?filters('section',['Berlangsung','Turnamen','Hasil akhir']):'';
 const rows=(feed[k]||[]).map((x,i)=>{
  if(activeSection===1){
   const key='fav:'+(x.id||x.name);
   const more=[...(x.qualifiers||[]),...(x.playoffs||[]).flatMap(y=>Array.isArray(y?.matches)?y.matches:[]),...(x.results||[])].filter(validPair);
   return row(h(x.name),[text(x.phase)||x.status,fmt(x.nextMatch||x.startsAt)].filter(Boolean).map(h).join(' · '),btn('fav:'+i,memo(key)==='1'?'★ '+tr('Diikuti'):'☆ '+tr('Ikuti')))+
    (more.length?'<details><summary>'+tr('Jadwal')+'</summary>'+more.map(y=>row(h(y.home)+' vs '+h(y.away),h(fmt(y.startsAt)),h(score(y.score)||'—'))).join('')+'</details>':'');
  }
  if(!validPair(x))return '';
  const open=activeSection===2&&matchGoals(x.events).length?
   '<button class="openMatch" data-act="match:'+i+'" aria-haspopup="dialog" aria-label="'+h(tr('Detail laga')+' · '+x.home+' · '+x.away)+'"></button>':'';
  return '<div class="line match18">'+matchSummary(x,activeSection===0)+open+'</div>';
 }).join('');
 return toolbar+(rows||empty(k));
}
let category='';
function packIcon(p){
 const shape=p.update?'M3 10a9 9 0 0 1 15-5l3 3m0-6v6h-6M21 14a9 9 0 0 1-15 5l-3-3m0 6v-6h6':
 p.installed?'M22 12a10 10 0 1 1-20 0 10 10 0 1 1 20 0M7 12l3 3 7-7':
 p.missing.length?'M5 10h14v11H5zM8 10V7a4 4 0 0 1 8 0v3M12 14v3':
 'M3 7l9-5 9 5v10l-9 5-9-5zM3 7l9 5 9-5M12 12v10M7.5 4.5l9 5';
 return '<svg class="packIcon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="'+shape+'"/></svg>';
}
function sizeLabel(size){
 return size<1024?size+' B':size<1048576?(size/1024).toFixed(1)+' KiB':(size/1048576).toFixed(2)+' MiB';
}
function repairs(){
 if(!scan||progress)return '';
 const rows=scan.map(p=>{
  const status=p.state==='valid'?'Valid':p.state==='missing'?tr('Hilang'):tr('Berubah');
  return '<label><input type="checkbox" data-repair="'+h(p.name)+'" '+(selected.has(p.name)?'checked ':'')+(p.repairable?'':'disabled')+'><span>'+h(p.title)+'</span><small>'+status+(p.state!=='valid'&&!p.repairable?' · '+tr('Versi asli tidak tersedia'):'')+'</small></label>';
 }).join('');
 return '<section class="pack18 scan18">'+(rows||tr('Belum ada paket'))+'<div class="group">'+btn('repair',tr('Perbaiki')+' ('+selected.size+')','primary',!selected.size)+btn('closeScan',tr('Tutup'))+'</div></section>';
}
function packs(){
 const cats=[...new Set(packages.map(p=>p.category||'CPK'))];
 if(!cats.includes(category))category='';
 const options=['',...cats].map((v,i)=>'<option value="'+h(v)+'" '+(v===category?'selected':'')+'>'+h(i?v:tr('Semua kategori'))+'</option>').join('');
 const entries=packages.filter(p=>!category||(p.category||'CPK')===category).map(p=>{
  const id=p.name,local=localPacks?.[id],active=progress?.id===id,blocked=!!progress||!catalog||!local;
  const remove=btn('remove:'+id,tr('Copot'),'minor',!!progress);
  let action;
  if(active)action=tr(suspended()?'Dijeda':'Memproses…');
  else if(!game.found)action=btn('folder',tr('Pilih folder'));
  else if(local?.damaged)action=btn('verify','Verify & Repair','minor',!!progress);
  else if(p.installed&&!p.update)action=remove;
  else if(p.missing.length)action='<small>'+tr('Perlu')+' '+p.missing.map(h).join(', ')+'</small>';
  else if(p.update)action=btn('update:'+id,local?.conflict?tr('Tinjau'):'Update','primary',blocked);
  else if(!local)action=tr(localPacks===null?'Pemeriksaan gagal':'Memeriksa…');
  else if(local.identical)action=btn('install:'+id,tr('Daftarkan'),'primary',blocked);
  else if(local.conflict)action=btn('replace:'+id,tr('Tinjau'),'minor',blocked);
  else if(!p.ready)action=btn('download:'+id,tr('Unduh'),'minor',blocked);
  else action=btn('install:'+id,tr('Pasang'),'primary',blocked);
  const status=[p.category||'CPK',p.installed&&!p.update&&!local?.damaged?tr('Terpasang'):'',p.required?tr('Wajib online'):tr('Opsional')].filter(Boolean);
  if(local){
   if(local.conflict)status.push(tr('Bentrok'));
   if(local.identical&&!p.installed)status.push(tr('Sudah ada'));
   if(local.damaged&&local.exists&&local.listed)status.push(tr('Berubah'));
   if(local.listed&&!local.exists)status.push(tr('Terdaftar'),tr('File hilang'));
   if(local.exists&&!local.listed)status.push(tr('Belum terdaftar'));
   if(local.damaged&&!local.exists&&!local.listed)status.push(tr('File hilang'),tr('Belum terdaftar'));
   if(local.duplicates.length)status.push(tr('Duplikat')+' · '+local.duplicates.join(', '));
  }
  const version=(p.update&&p.previous!==p.version?h(p.previous||'—')+' → ':'')+h(p.version||'');
  return '<section class="pack18 '+(p.update?'hasUpdate':p.installed?'isInstalled':'')+'"><div class="packRow">'+packIcon(p)+'<div class="packText">'+
   '<span class="packTag">'+status.map(h).join(' · ')+'</span><div class="packTitle"><h3>'+h(p.title)+'</h3><span dir="ltr">'+version+'</span></div>'+
   (p.description?'<p>'+h(p.description)+'</p>':'')+'</div><span class="packSize">'+sizeLabel(p.size)+'</span><div class="packAction">'+action+'</div></div>'+

   '<details><summary>'+tr(p.changelog?'Catatan versi':'Rincian')+'</summary>'+(p.changelog?'<p class="patchNotes">'+h(p.changelog)+'</p>':'')+
   '<p class="desc">'+h(id)+' · '+h(p.source)+' · Data Pack '+h(p.dp_ver)+' · EXE '+h(p.exe_ver)+' · #'+p.order+'</p>'+
   (p.update?remove:'')+'</details></section>';
 }).join('');
 const count=packages.filter(p=>p.update).length;
 const info=catalog===null?'Memuat…':!catalog?'Katalog tidak tersedia':!entries?'Belum ada paket':'';
 return '<div class="bar refresh18">'+(cats.length?'<select aria-label="'+tr('Semua kategori')+'" id="category">'+options+'</select>':'')+
  '<span>'+(info?tr(info):count?count+' '+tr('Pembaruan tersedia'):'')+'</span>'+btn('verify','Verify & Repair','minor',!game.found||!!progress)+btn('catalog',tr('Muat ulang'),'minor',!!progress)+'</div>'+
 (progress?'<section class="pack18 running18">'+transferBar()+'<div class="group">'+transferButtons()+'</div></section>':repairs())+entries;
}
function settings(){
 return row('PES 2018',h(game.folder||tr('Belum dipilih')),btn('folder',tr(game.found?'Ganti folder':'Pilih folder')))+
 row(tr('Bahasa'),'','<select aria-label="Language" id="language">'+['Indonesia','English','Español','Português','Български','العربية'].map((l,i)=>'<option value="'+langCodes[i]+'" '+(lang===langCodes[i]?'selected':'')+'>'+l+'</option>').join('')+'</select>')+
 row('HOSTS',h(game.ip),game.backup?btn('disconnect','Disconnect'):status?.routes===8?tr('Terpasang'):btn('connect','Connect','primary',!game.found))+
 row(tr('Portal pemain'),'',btn('account',tr('Profil')+' ↗')+' '+btn('rankings',tr('Peringkat')+' ↗'))+
 row('Revived Connect','1.3.0 · PC x64'+(release?.cached?' · '+tr('Data tersimpan'):'')+(release&&!release.known?' · '+tr('Versi belum terverifikasi'):''),'<div class="group">'+(release?.newer?btn('upgrade','Update '+h(release.latest),'primary',!!progress&&!suspended()):btn('version',tr('Cek lagi')))+btn('credits',tr('Kredit'))+'</div>')
}
function network(){
 const yes=v=>!status?'—':v?tr('Terjangkau'):tr('Tidak merespons');
 return row('HTTP · '+h(game.ip)+':'+h(game.port),connection(),btn('check',tr(checking?'Memeriksa…':'Cek lagi'),'minor',checking))+
 row('HOSTS',status&&status.routes>=0?status.routes+' / 8 '+tr('domain'):'—',status?.routes===8?tr('Terpasang'):btn('connect','Connect','primary',!game.found))+
 row('Gate · TCP '+h(game.gate),'',yes(status?.gate))+row('STUN · UDP '+h(game.stun),'',yes(status?.stun))+
 row('GameRelay · UDP '+h(game.relay),'',tr('Belum diuji'))+row(tr('Portal pemain'),'',(feed.status||feed.news)?tr('Terjangkau'):tr('Data belum tersedia'))
}
function articles(){
 return (news().map(x=>'<details class="article"><summary><small>'+h(x.category)+'</small> '+h(text(x.title))+'</summary><p>'+h(text(x.body)||text(x.summary))+'</p></details>').join('')||empty('news','Belum ada berita'))+
 '<div class="group">'+btn('account',tr('Profil')+' ↗')+btn('rankings',tr('Peringkat')+' ↗')+'</div>'
}
const pages=[home,matches,ranking,network,settings,packs,board,articles];
function draw(){
 const offsets=[...panel.querySelectorAll('.dash18,.panelBody')].map(el=>el.scrollTop);
 const prev=document.activeElement,focus=prev?.dataset.act,open=[...panel.querySelectorAll('details')].map(x=>x.open),scroll=$('.stage18').scrollTop;
 decorate();
 const output=pages[s.page]();
 panel.innerHTML=s.page===0||s.page===6?output:'<div class="banner"><h2>'+(s.page===5?'Patch Manager':h(tr(labels[s.page])))+'</h2></div><div class="sheet">'+output+'</div>';
 panel.querySelectorAll('details').forEach((x,i)=>x.open=!!open[i]);
 panel.querySelectorAll('.dash18,.panelBody').forEach((el,i)=>el.scrollTop=offsets[i]||0);
 if(focus&&!prev.isConnected)[...panel.querySelectorAll('button')].find(b=>b.dataset.act===focus)?.focus({preventScroll:true});
 $('.stage18').scrollTop=scroll;
 app.classList.toggle('busy18',busy);
}
function go(page){
 s.page=page;panel.innerHTML='';draw();$('.stage18').scrollTop=0;
 panel.classList.remove('in18');void panel.offsetWidth;panel.classList.add('in18');
 if(page===5&&!progress)send('catalog');
}
app.onclick=e=>{
 const b=e.target.closest('button');if(!b||busy)return;
 if(b.dataset.go!==undefined){go(+b.dataset.go);return}
 const cmd=b.dataset.act||'', [key,val]=cmd.split(':');
 if(['section','rank','league','usercat','teamcat'].includes(key)){s[key]=Number(val);draw();return}
 if(key==='to'){if(+val===1)s.section=0;go(+val);return}
 if(key==='results'){s.section=2;go(1);return}
 if(key==='match'){showMatch(+val);return}
 if(key==='fav'){const x=feed.competitions[+val],id='fav:'+(x.id||x.name);save(id,memo(id)==='1'?'0':'1');draw();return}
 if(key==='prev'||key==='next'){s.photo=(s.photo+(key==='prev'?2:1))%3;save('photo',s.photo);draw();return}
 if(key==='closeScan'){scan=null;selected.clear();draw();return}
 if(key==='repair'){if(selected.size)send('repair:'+Array.from(selected).join(','));return}
 if(key==='dismiss'){toast('');return}
 if(key==='play'||key==='offline')toast(tr('Memproses…'));
 send(cmd)
};
app.onchange=e=>{
 if(e.target.dataset.repair){const id=e.target.dataset.repair;if(e.target.checked)selected.add(id);else selected.delete(id);draw();return}
 if(e.target.id==='language'){lang=e.target.value;save('lang',lang);draw()}
 if(e.target.id==='category'){category=e.target.value;panel.innerHTML='';draw()}
};
let queue;
window.chrome.webview.addEventListener('message',e=>{
 const {kind,data}=e.data;
 switch(kind){
 case 'message':toast(data);return;
 case 'accountPrompt':accountPrompt(data);return;
 case 'accountNotice':toast(accountText(data)||tr(data!=='browser'?'Login otomatis dengan ID Pemain gagal. Silakan masuk di web.':'Halaman akun tidak dapat dibuka.'));return;
 case 'game':game=data;break;
 case 'status':status=data;break;
 case 'checking':checking=data;break;
 case 'busy':busy=data;toast(data?tr('Memproses…'):'');break;
 case 'feed':feed[data.name]=cleanFeed(data.name,data.items);times[data.name]=Date.now();break;
 case 'catalog':catalog=data;break;
 case 'packages':packages=data;localPacks=undefined;break;
 case 'localPacks':localPacks=data;break;
 case 'release':release=data;break;
 case 'scan':scan=data;selected.clear();break;
 case 'progress':{
  const previous=progress;
  progress=data;
  if(data&&previous?.id===data.id&&previous.phase===data.phase&&previous.number===data.number){
   const bar=panel.querySelector('.transfer18');
   if(bar)bar.outerHTML=transferBar();
   return;
  }
  break;
 }
 }
 clearTimeout(queue);queue=setTimeout(draw,35)
});
setInterval(()=>{
 if(document.hidden)return;
 if(game.community!==false&&Date.now()-(times.live||0)>45000){feed.live=null;draw()}
 send('refresh')
},30000);
document.addEventListener('visibilitychange',()=>{if(!document.hidden){if(game.community!==false&&Date.now()-(times.live||0)>45000){feed.live=null;draw()}send('refresh')}});
draw();send('ready');
