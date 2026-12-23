import {readFileSync,writeFileSync,cpSync,mkdirSync} from 'node:fs';
const read=file=>readFileSync('WashFlow/'+file,'utf8');
const packages=[...read('Models/Store.cs').matchAll(/Name="([^"]+)", Icon="(\w[\w-]*)", Minutes=(\d+), Price=(\d+), Description="([^"]+)"/g)]
 .map(([,name,icon,minutes,price,description],i)=>({id:i+1,name,icon,minutes:+minutes,price:+price,description}));
if(packages.length!==6)throw Error('Check service catalogue');
cpSync('WashFlow/wwwroot','dist',{recursive:true});
cpSync('demo/app.js','dist/app.js');
writeFileSync('dist/catalogue.js','const packages='+JSON.stringify(packages));
const layout=read('Views/Shared/_Layout.cshtml');
const head=layout.slice(layout.indexOf('<!DOCTYPE'),layout.indexOf('     <nav>')).replace('@ViewData["Title"]','Car wash demo').replace(' asp-append-version="true"','');
const foot=layout.slice(layout.indexOf('<footer>')).replace(' asp-append-version="true"','').replace('</body>','<script src="/catalogue.js"></script><script src="/app.js"></script></body>');
const home=read('Views/Home/Index.cshtml');
const tile=home.slice(home.indexOf('    <a href="/Bookings/Book?')).split('\n }')[0];
const cards=packages.map(p=>tile.replace('@Shop.Money(p.Price)','R'+p.price).replace(/@p\.(\w+)/g,(_,key)=>p[key.toLowerCase()])).join('');
const intro=home.slice(home.indexOf('<section'),home.indexOf('@foreach'))+cards+home.slice(home.indexOf('\n }')+3);
for(const route of ['','Bookings','Bookings/Book','Staff']){
 const folder='dist/'+route;
 mkdirSync(folder,{recursive:true});
 const html=head+`<nav><a href="/">Home</a><a href="/#services">Services</a><a href="/Bookings/">My bookings</a><a href="/Staff/">Staff desk</a></nav>
 <div class="actions"><a class="btn primary" href="/Bookings/Book/">Book a wash <i class="ic arrow-right"></i></a></div></div></div></header>
 <div class="text-center py-2 bg-info-subtle small">Interactive demo · Saved on this browser only · No real reservations</div>
 <main id="screen" class="${route?'shell inner':''}" data-route="${route}">${route?'':intro}</main>`+foot;
 if(html.includes('@'))throw Error('Unrendered Razor markup');
 writeFileSync(folder+'/index.html',html.replaceAll('href="/Bookings/Book?', 'href="/Bookings/Book/?').replaceAll('href="/Bookings/Book"', 'href="/Bookings/Book/"'));
}
