(() => {
const $=id=>document.getElementById(id);
const root=$('screen'), route=root.dataset.route;
if(!route)return;
const key='washflow.demo.1';
const load=()=>JSON.parse(localStorage.getItem(key)||'[]');
const save=items=>localStorage.setItem(key,JSON.stringify(items));
const query=new URLSearchParams(location.search);
const states=['Booked','Checked in','Washing','Drying','Quality check','Ready for collection','Collected','Cancelled'];
const time=m=>String(Math.floor(m/60)).padStart(2,'0')+':'+String(m%60).padStart(2,'0');
const dateAt=n=>new Date(Date.now()+7200000+n*86400000).toISOString().slice(0,10);
const esc=value=>String(value).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
function available(day,start,minutes,plate,skip){
 const others=load().filter(b=>b.id!==skip && b.status<6 && b.day===day && start<b.start+b.minutes && b.start<start+minutes);
 if(plate && others.some(b=>b.plate===plate))return;
 return [1,2,3].find(n=>!others.some(b=>b.bay===n));
}
function book(){
 const old=load().find(b=>b.id===query.get('edit') && b.status===0);
 const selected=old?.idPackage || Number(query.get('packageId')) || 1;
 root.innerHTML=`<div class="kicker">Bloemfontein · South Africa</div><h2>${old?'Reschedule':'Book a wash'}</h2>
 <form class="columns" id="order"><div class="stack">
 <section class="cardbox stack"><h3>1. Choose your wash</h3>
 <select id="service" aria-label="Wash package">${packages.map(p=>`<option value="${p.id}" ${p.id===selected?'selected':''}>${p.name} · R${p.price}</option>`).join('')}</select><p id="desc"></p></section>
 <section class="cardbox stack"><h3>2. Pick a time</h3><label>Booking date<input id="day" type="date" min="${dateAt(0)}" max="${dateAt(30)}" value="${old && old.day>=dateAt(0)?old.day:dateAt(1)}" required></label>
 <small>Available start times · SAST</small><div class="slots" id="slots"></div></section>
 <section class="cardbox stack"><h3>3. Vehicle details</h3><small>Use fictional details for this demo.</small>
 <label>Make and model<input id="car" maxlength="60" placeholder="Toyota Corolla" required></label>
 <label>Registration number<input id="plate" maxlength="16" placeholder="ABC 123 FS" pattern="[A-Za-z0-9 ]{2,16}" required></label></section></div>
 <aside class="cardbox summary stack"><div class="kicker">Your booking</div><h3 id="name"></h3><span id="duration"></span><span id="when"></span>
 <div class="spread total">Pay on site<strong id="price"></strong></div><button class="btn primary" id="submit">${old?'Save changes':'Confirm demo booking'}</button><small>No real appointment or payment will be made.</small></aside></form>`;
 $('car').value=old?.car||''; $('plate').value=old?.plate||'';
 const pkg=()=>packages[$('service').selectedIndex];
 function valid(d,m){return d>=dateAt(0)&&d<=dateAt(30)&&Date.parse(d+'T'+time(m)+':00+02:00')>Date.now()}
 function summary(){
  const pick=$('order').elements.Minute?.value;
  $('when').textContent=pick?$('day').value+' · '+time(+pick)+' – '+time(+pick+pkg().minutes):'Choose a time';
 }
 function refresh(){
  const p=pkg(), d=$('day').value;
  $('desc').textContent=p.description; $('name').textContent=p.name; $('duration').textContent=p.minutes+' minutes'; $('price').textContent='R'+p.price;
  let html='';
  for(let m=480;m+p.minutes<=1080;m+=15)
   if(valid(d,m)&&available(d,m,p.minutes,null,old?.id))html+=`<label><input type="radio" name="Minute" value="${m}" required ${old?.start===m?'checked':''}><span>${time(m)}</span></label>`;
  $('slots').innerHTML=html||'<p>No times left. Choose another date.</p>'; $('submit').disabled=!html;summary();
 }
 $('service').onchange=$('day').onchange=refresh; $('slots').onchange=summary;refresh();
 $('order').onsubmit=e=>{
  e.preventDefault();
  const day=$('day').value,start=Number(new FormData(e.target).get('Minute')),p=pkg();
  const car=$('car').value.trim(),plate=$('plate').value.toUpperCase().replaceAll(' ','');
  if(!car||plate.length<2)return alert('Check vehicle details.');
  const bay=available(day,start,p.minutes,plate,old?.id);
  if(!bay||!valid(day,start)||start<480||start+p.minutes>1080){alert('Choose another time.');refresh();return}
  const items=load();
  if(old&&!items.some(b=>b.id===old.id&&b.status===0))return location.reload();
  const item={id:old?.id||crypto.randomUUID().slice(0,8),day,start,bay,car,plate,idPackage:p.id,minutes:p.minutes,price:p.price,status:0};
  save([item,...items.filter(b=>b.id!==item.id)]);
  location.assign('/Bookings/');
 };
}
function list(){
 const staff=route==='Staff';
 const items=load().sort((a,b)=>a.day.localeCompare(b.day)||a.start-b.start);
 const receipt=items.find(b=>b.id===query.get('receipt')&&b.payment);
 root.innerHTML=`<div class="kicker">WashFlow · Demo</div><h2>${receipt?'Sample receipt':staff?'Staff desk':'My bookings'}</h2>
 <div class="actions my-4"><a class="btn primary" href="/Bookings/Book/">Book a wash</a>
 <a class="btn outline" href="${staff?'/Bookings/':'/Staff/'}">${staff?'My bookings':'Simulate wash progress'}</a>
 ${items.length?'<button id="reset" class="btn outline">Clear demo data</button>':''}</div>
 <div class="stack" id="records">${!items.length?'<section class="cardbox">No bookings yet. Book a demo wash to try the full process.</section>':''}</div>`;
 if($('reset'))$('reset').onclick=()=>{if(confirm('Clear all WashFlow demo bookings on this browser?')){localStorage.removeItem(key);location.assign('/Bookings/')}};
 for(const b of receipt?[receipt]:items){
  const node=document.createElement('section'); node.className='cardbox stack';
  const status=b.status;
  node.innerHTML=`<div class="spread flex-wrap"><div class="kicker">WF-${esc(b.id)} · Bay ${b.bay}</div><strong>${states[status]}</strong></div>
   <h3>${packages[b.idPackage-1].name} · R${b.price}</h3>
   <div>${esc(b.car)} · ${esc(b.plate)}<br>${esc(b.day)} · ${time(b.start)} – ${time(b.start+b.minutes)} SAST</div>
   ${b.payment?'<b>Simulated payment · '+esc(b.payment)+'</b>':''}
   ${status===5?'<div role="status" class="alert alert-success">Your car is ready for collection.</div>':''}
   <div class="actions"></div>`;
  const actions=node.lastElementChild;
  function button(label,fn){
   const el=document.createElement('button');el.className='btn outline';el.textContent=label;el.onclick=fn;actions.append(el);
  }
  function change(next,payment){
   const all=load(),row=all.find(x=>x.id===b.id);
   if(!row||row.status!==status)return list();
   row.status=next;if(payment)row.payment=payment;save(all);list();
  }
  if(receipt)button('Print receipt',()=>window.print());
  else if(status===6)button('Receipt',()=>location.assign('/Bookings/?receipt='+b.id));
  else if(staff&&status<5)button(['Check in','Start washing','Start drying','Quality check','Ready for collection'][status],()=>change(status+1));
  else if(staff&&status===5){
   const method=document.createElement('select');method.ariaLabel='Payment method';method.innerHTML='<option>Cash</option><option>Card</option><option>EFT</option>';actions.append(method);
   button('Simulate payment & collection',()=>change(6,method.value));
  }
  if(status===0){
   button('Reschedule',()=>location.assign('/Bookings/Book/?edit='+b.id));
   button('Cancel booking',()=>{if(confirm('Cancel this demo booking?'))change(7)});
  }
  $('records').append(node);
 }
}
if(route==='Bookings/Book')book();
else {list();window.addEventListener('storage',list)}
window.addEventListener('pageshow',e=>{if(e.persisted)location.reload()});
})();
