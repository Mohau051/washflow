const spray = document.querySelector('.spray');
if (spray && !matchMedia('(prefers-reduced-motion: reduce)').matches) {
    for (let i=0; i<65; i++) {
        const drop=document.createElement('i');
        drop.style.left=Math.random()*100+'%';
        drop.style.top=Math.random()*100+'%';
        drop.style.animationDelay=-Math.random()*3+'s';
        drop.style.animationDuration=(2+Math.random()*3)+'s';
        spray.append(drop);
    }
}

const booking=document.querySelector('#booking');
if (booking) {
    const service=document.querySelector('#PackageId');
    const day=document.querySelector('#Day');
    const slots=document.querySelector('#slots');
    const previous=document.querySelector('#previous');
    const id=document.querySelector('#Id').value;
    const time=m=>String(Math.floor(m/60)).padStart(2,'0')+':'+String(m%60).padStart(2,'0');
    let latest=0;

    function summary() {
        const option=service.selectedOptions[0];
        document.querySelector('#description').textContent=option.dataset.description;
        document.querySelector('#selected').textContent=option.text.split(' · ')[0];
        document.querySelector('#price').textContent=option.dataset.price;
        document.querySelector('#duration').textContent=option.dataset.time;
        const minute=slots.querySelector('input:checked')?.value;
        document.querySelector('#when').textContent=minute ?
            day.value+' · '+time(+minute)+' – '+time(+minute+Number(option.dataset.time)) : 'Choose a time';
        for (const link of document.querySelectorAll('.login-link')) {
            const url=new URL(link.href);
            const query=new URLSearchParams({packageId:service.value, day:day.value});
            if (minute) query.set('minute',minute);
            url.searchParams.set('returnUrl','/Bookings/Book?'+query);
            link.href=url;
        }
        const submit=document.querySelector('#confirm');
        if (submit) submit.disabled=!minute;
    }

    async function reloadTimes() {
        const current=++latest;
        slots.innerHTML='<p>Checking the bays…</p>';
        summary();
        if (!day.checkValidity()) {
            slots.innerHTML='<p>Choose a date in the booking window.</p>';
            return;
        }
        try {
            const query=new URLSearchParams({day:day.value, packageId:service.value, id});
            const result=await fetch('/Bookings/Slots?'+query);
            if (!result.ok) throw new Error();
            const times=await result.json();
            if (current!==latest) return;
            slots.innerHTML=times.map(m=>
                '<label><input type="radio" name="Minute" value="'+m+'" required><span>'+time(m)+'</span></label>'
            ).join('') || '<p>No times left. Choose another date.</p>';
        } catch {
            if (current===latest) slots.innerHTML='<p>Could not check availability. Try another date or refresh.</p>';
        }
    }

    previous?.addEventListener('change',()=>{
        const v=previous.selectedOptions[0].dataset;
        for (const key of ['Car','Plate','Phone']) document.getElementById(key).value=v[key.toLowerCase()] || '';
    });
    day.addEventListener('change',reloadTimes);
    service.addEventListener('change',reloadTimes);
    slots.addEventListener('change',summary);
    summary();
}

const tracker=document.querySelector('#tracker');
if (tracker) {
    async function update() {
        if (document.hidden) return;
        try {
            const res=await fetch('/Bookings/Progress');
            if (res.redirected) return location.reload();
            if (!res.ok) return;
            const rows=await res.json();
            if (rows.map(b=>b.id+'-'+b.revision).join(',')!==tracker.dataset.version) location.reload();
        } catch { /* Retry at the next interval. */ }
    }
    document.addEventListener('visibilitychange',update);
    setInterval(update,8000);
}
