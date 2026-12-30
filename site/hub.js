const byId=id=>document.getElementById(id);
let en=false, releases=null, failed=false;
const nodes=[...document.querySelectorAll('[data-en]')];
nodes.forEach(n=>n.dataset.ko=n.textContent);
function render(){
 document.documentElement.lang=en?'en':'ko';
 nodes.forEach(n=>n.textContent=en?n.dataset.en:n.dataset.ko);
 byId('lang').textContent=en?'한국어':'EN';
 byId('shot').src=en?'home-en.png':'home-ko.png';
 byId('shot').alt=en?'JIT HUB Home':'JIT HUB 홈';
 const label=byId('latest'),box=byId('assets');
 box.replaceChildren();
 if(failed){label.textContent=en?'Unable to check versions. See all releases.':'버전을 확인하지 못했습니다. 전체 릴리스를 확인하세요.';return}
 if(!releases){label.textContent=en?'Checking GitHub…':'GitHub 확인 중…';return}
 const rel=releases.find(r=>!r.draft&&!r.prerelease)||releases.find(r=>!r.draft);
 if(!rel){label.textContent=en?'No public release yet.':'아직 공개 릴리스가 없습니다.';return}
 label.textContent=rel.tag_name+(rel.prerelease?(en?' · Unsigned validation build. For testing only.':' · 미서명 검증용 빌드입니다. 테스트용으로만 사용하세요.'):'');
 const assets=[['JIT-HUB-Setup-x64.exe',en?'Installer':'설치 프로그램'],['JIT-HUB-Portable-x64.zip','Portable ZIP'],['SHA256SUMS.txt','SHA-256']];
 for(const [name,title] of assets){
  const url='https://github.com/jinjiofficial/JIT-Hub/releases/download/'+rel.tag_name+'/'+name;
  if(!rel.assets.some(a=>a.name===name&&a.browser_download_url===url&&a.state==='uploaded'))continue;
  const link=document.createElement('a');link.href=url;link.className='btn '+(name.endsWith('.exe')?'primary':'secondary');link.textContent=title;box.appendChild(link);
 }
}
byId('lang').onclick=()=>{en=!en;render()};
render();
fetch('https://api.github.com/repos/jinjiofficial/JIT-Hub/releases',{credentials:'omit'})
.then(r=>{if(!r.ok)throw Error();return r.json()}).then(data=>{releases=data;render()}).catch(()=>{failed=true;render()});
