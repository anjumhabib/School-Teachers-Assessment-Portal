var EduScopeBundle=(function(C){"use strict";var ot=Object.defineProperty;var st=(C,$,A)=>$ in C?ot(C,$,{enumerable:!0,configurable:!0,writable:!0,value:A}):C[$]=A;var S=(C,$,A)=>st(C,typeof $!="symbol"?$+"":$,A);class ${static setToken(t){this.token=t,typeof localStorage<"u"&&(t?localStorage.setItem("eduscope_token",t):localStorage.removeItem("eduscope_token"))}static getToken(){return this.token?this.token:typeof localStorage<"u"?localStorage.getItem("eduscope_token"):null}static getBaseUrl(){return typeof window<"u"&&window.EDUSCOPE_API_BASE?window.EDUSCOPE_API_BASE:""}static getFullUrl(t){if(t.startsWith("http://")||t.startsWith("https://"))return t;const e=this.getBaseUrl().replace(/\/+$/,""),o=t.startsWith("/")?t:`/${t}`;return e?`${e}${o}`:o}static async request(t,e={}){const o={"Content-Type":"application/json",Accept:"application/json",...e.headers||{}},n=this.getToken();n&&(o.Authorization=`Bearer ${n}`);const r=this.getFullUrl(t);try{const s=await fetch(r,{...e,headers:o});return s.status===204?{success:!0,data:null,message:null,errors:null,correlationId:null}:await s.json()}catch(s){return{success:!1,data:null,message:s.message||"Network communication error occurred.",errors:null,correlationId:null}}}static get(t){return this.request(t,{method:"GET"})}static post(t,e){return this.request(t,{method:"POST",body:JSON.stringify(e)})}static put(t,e){return this.request(t,{method:"PUT",body:JSON.stringify(e)})}static delete(t){return this.request(t,{method:"DELETE"})}}S($,"token",typeof localStorage<"u"?localStorage.getItem("eduscope_token"):null);function A(c,t=3200){let e=document.getElementById("toast");e||(e=document.createElement("div"),e.id="toast",e.className="toast",document.body.appendChild(e)),e.textContent=c,e.style.display="block",setTimeout(()=>{e&&(e.style.display="none")},t)}function U(c,t,e=""){var n;D();const o=document.createElement("div");o.id="active-modal-cover",o.className="modal-cover",o.innerHTML=`
    <div class="modal">
      <div class="modal-h">
        <h3 class="section-title">${c}</h3>
        <button class="btn sm" id="btn-close-modal">✕</button>
      </div>
      <div class="modal-b">${t}</div>
      ${e?`<div class="modal-f">${e}</div>`:""}
    </div>
  `,document.body.appendChild(o),(n=document.getElementById("btn-close-modal"))==null||n.addEventListener("click",D),o.addEventListener("click",r=>{r.target===o&&D()})}function D(){const c=document.getElementById("active-modal-cover");c&&c.remove()}function i(c){return String(c??"").replace(/&/g,"&amp;").replace(/</g,"&lt;").replace(/>/g,"&gt;").replace(/"/g,"&quot;").replace(/'/g,"&#39;")}function g(c,t=1){return c==null||Number.isNaN(c)?"N/A":`${Number(c).toFixed(t).replace(/\.0+$/,"").replace(/(\.\d*[1-9])0+$/,"$1")}%`}function W(){let c=document.getElementById("eduscope-chart-tooltip");return c||(c=document.createElement("div"),c.id="eduscope-chart-tooltip",c.className="chart-tooltip",c.setAttribute("role","status"),c.setAttribute("aria-live","polite"),c.hidden=!0,document.body.appendChild(c)),c}function B(c,t){const e=W();e.innerHTML=t,e.hidden=!1;const o=c.getBoundingClientRect(),n=window.scrollX||document.documentElement.scrollLeft,r=window.scrollY||document.documentElement.scrollTop,s=Math.max(8,o.top+r-e.offsetHeight-8),d=Math.min(Math.max(8,o.left+n+o.width/2-e.offsetWidth/2),(document.documentElement.clientWidth||window.innerWidth)+n-e.offsetWidth-12);e.style.top=`${s}px`,e.style.left=`${d}px`}function N(){const c=document.getElementById("eduscope-chart-tooltip");c&&(c.hidden=!0)}function T(c){c.querySelectorAll("[data-tooltip]").forEach(e=>{const o=e.getAttribute("data-tooltip")||"",n=e.getAttribute("data-href");e.addEventListener("mouseenter",()=>B(e,o)),e.addEventListener("mouseleave",N),e.addEventListener("focus",()=>B(e,o)),e.addEventListener("blur",N),n&&(e.style.cursor="pointer",e.addEventListener("click",()=>{window.location.href=n}),e.addEventListener("keydown",r=>{(r.key==="Enter"||r.key===" ")&&(r.preventDefault(),window.location.href=n)}))})}function k(c,t="No data for this period"){c.innerHTML=`
    <div class="chart-empty-state" role="status">
      <div class="chart-empty-icon" aria-hidden="true">◔</div>
      <div class="chart-empty-title">${i(t)}</div>
      <div class="subtle small">Adjust date range, academic session, or filters to inspect another cohort.</div>
    </div>
  `}function _(c,t){if(!t||t.totalAssessmentsCount===0){k(c,"No assessments found for this period");return}const e=t.totalAssessmentsCount,o=t.segments.filter(u=>u.count>0),n=58,r=2*Math.PI*n;let s=0;const d=o.map(u=>{const v=u.count/e,p=Math.max(v*r,2),f=-s*r;s+=v;const a=g(u.percentage,1),b=`<strong>${i(u.label)}</strong><br/>${u.count} of ${e} assessment(s) (${a})`,l=`${u.label}: ${u.count} of ${e} (${a})`;return`<circle cx="80" cy="80" r="${n}" fill="none" stroke="${i(u.color)}" stroke-width="20"
        stroke-dasharray="${p.toFixed(2)} ${r.toFixed(2)}"
        stroke-dashoffset="${f.toFixed(2)}"
        tabindex="0" role="button" aria-label="${i(l)}"
        data-tooltip="${i(b)}"
        ${u.drillDownUrl?`data-href="${i(u.drillDownUrl)}"`:""}
        class="chart-focusable" />`}).join(""),h=t.segments.map(u=>{const v=g(u.percentage,1),p=`<strong>${i(u.label)}</strong><br/>${u.count} of ${e} (${v})`;return`
        <div class="chart-legend-row ${u.drillDownUrl?"is-clickable":""}"
             tabindex="0"
             role="${u.drillDownUrl?"link":"listitem"}"
             aria-label="${i(`${u.label}: ${u.count} of ${e} (${v})`)}"
             data-tooltip="${i(p)}"
             ${u.drillDownUrl?`data-href="${i(u.drillDownUrl)}"`:""}>
          <span class="chart-legend-label">
            <span class="chart-swatch" style="background:${i(u.color)};"></span>
            <span>${i(u.label)}</span>
          </span>
          <span class="chart-legend-val">
            <strong>${u.count}</strong>
            <span class="subtle small">(${v})</span>
          </span>
        </div>
      `}).join("");c.innerHTML=`
    <div class="chart-donut-layout">
      <div class="chart-donut-svg-wrap">
        <svg viewBox="0 0 160 160" class="chart-donut-svg" role="img" aria-label="${i(t.title)}: ${e} total assessments, ${t.approvedCount} approved (${g(t.completionRate,1)})">
          <title>${i(t.title)}</title>
          <desc>${t.approvedCount} approved out of ${e} individual assessments across ${t.scheduledTasksCount} scheduled tasks.</desc>
          <g transform="rotate(-90 80 80)">
            <circle cx="80" cy="80" r="${n}" fill="none" stroke="#eef2f8" stroke-width="20" />
            ${d}
          </g>
          <text x="80" y="75" text-anchor="middle" class="chart-donut-center-num">${e}</text>
          <text x="80" y="94" text-anchor="middle" class="chart-donut-center-sub">Assessments</text>
        </svg>
      </div>
      <div class="chart-legend-list" role="list">
        ${h}
      </div>
    </div>
    <div class="chart-meta-foot">
      <span>Grain: ${i(t.grainLabel)} · ${t.scheduledTasksCount} scheduled task(s)${t.cancelledTasksCount>0?` (${t.cancelledTasksCount} cancelled excluded)`:""}</span>
      <span>Completion: <strong>${g(t.completionRate,1)}</strong> (${t.approvedCount} / ${e})</span>
    </div>
  `,T(c)}function V(c,t){if(!t||!t.buckets||t.buckets.length===0){k(c,"No data for this period");return}if(!t.buckets.some(m=>m.eligibleAssessmentsCount>0||m.approvalEventsCount>0)){k(c,"No data for this period");return}const o=t.buckets,n=640,r=230,s=44,d=20,h=18,u=42,v=n-s-d,p=r-h-u,f=[0,25,50,75,100].map(m=>{const y=h+p-m/100*p;return`
        <line x1="${s}" y1="${y.toFixed(1)}" x2="${n-d}" y2="${y.toFixed(1)}" stroke="#e7ebf2" stroke-dasharray="3 3" />
        <text x="${s-8}" y="${(y+4).toFixed(1)}" text-anchor="end" class="chart-axis-text">${m}%</text>
      `}).join(""),a=o.length,b=m=>a===1?s+v/2:s+m*v/(a-1),l=[];o.forEach((m,y)=>{if(m.completionRate!==null&&m.completionRate!==void 0){const L=b(y),w=h+p-Math.min(100,Math.max(0,m.completionRate))/100*p;l.push({x:L,y:w,b:m})}});const x=l.length>1?l.map((m,y)=>`${y===0?"M":"L"}${m.x.toFixed(1)} ${m.y.toFixed(1)}`).join(" "):"",M=l.length>1?`${x} L${l[l.length-1].x.toFixed(1)} ${(h+p).toFixed(1)} L${l[0].x.toFixed(1)} ${(h+p).toFixed(1)} Z`:"",E=Math.max(1,...o.map(m=>m.approvalEventsCount)),R=o.map((m,y)=>{if(m.approvalEventsCount<=0)return"";const L=b(y),w=Math.max(4,m.approvalEventsCount/E*(p*.35)),P=Math.min(18,Math.max(8,v/Math.max(a*2.5,6))),I=h+p-w;return`<rect x="${(L-P/2).toFixed(1)}" y="${I.toFixed(1)}" width="${P.toFixed(1)}" height="${w.toFixed(1)}" rx="3" fill="#dbe6ff" />`}).join(""),X=a>10?Math.ceil(a/8):1,Y=o.map((m,y)=>y%X!==0&&y!==a-1?"":`<text x="${b(y).toFixed(1)}" y="${r-14}" text-anchor="middle" class="chart-axis-text">${i(m.label)}</text>`).join(""),Z=o.map((m,y)=>{const L=b(y),w=m.completionRate!==null&&m.completionRate!==void 0,P=w?h+p-Math.min(100,Math.max(0,m.completionRate))/100*p:h+p,I=g(m.completionRate,1),K=g(m.averageApprovedScore,2),tt=`<strong>${i(m.label)}</strong><br/>Cohort Completion: <strong>${I}</strong> (${m.finallyApprovedCount} / ${m.eligibleAssessmentsCount})<br/>Avg Approved Score: ${K}<br/>Approval Events in Period: ${m.approvalEventsCount}`,et=`${m.label}: completion ${I} (${m.finallyApprovedCount} of ${m.eligibleAssessmentsCount}), approval events ${m.approvalEventsCount}`;return`<circle cx="${L.toFixed(1)}" cy="${P.toFixed(1)}" r="${w?5:3.5}"
        fill="${w?"#2863e6":"#94a3b8"}" stroke="#ffffff" stroke-width="2"
        tabindex="0" role="button" aria-label="${i(et)}"
        data-tooltip="${i(tt)}" class="chart-focusable" />`}).join("");c.innerHTML=`
    <div class="chart-svg-scroll">
      <svg viewBox="0 0 ${n} ${r}" class="chart-line-svg" role="img" aria-label="${i(t.title)}">
        <title>${i(t.title)}</title>
        <desc>${i(t.cohortDateBasisLabel)}</desc>
        ${f}
        ${R}
        ${M?`<path d="${M}" fill="rgba(40,99,230,0.09)" />`:""}
        ${x?`<path d="${x}" fill="none" stroke="#2863e6" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round" />`:""}
        ${Z}
        ${Y}
      </svg>
    </div>
    <div class="chart-inline-legend">
      <span><span class="chart-swatch" style="background:#2863e6;"></span> Cohort Completion Rate (%) — ScheduledDate</span>
      <span><span class="chart-swatch" style="background:#dbe6ff; border:1px solid #93b4f5;"></span> Approval Decision Events (AssessmentApprovalHistory)</span>
    </div>
  `,T(c)}function z(c,t){if(!t||!t.items||t.items.length===0){k(c,"No coordinator workload data for this period");return}const e=t.items.map(o=>{const n=o.completionRate??0,r=g(o.completionRate,1),s=`<strong>${i(o.coordinatorName)}</strong> (${i(o.branchName)})<br/>Completion: <strong>${r}</strong> (${o.approvedCount} / ${o.assessmentCount})<br/>Submitted: ${o.submittedAwaitingReviewCount} · Pending: ${o.pendingCount} · Returned: ${o.returnedCount} · Overdue: ${o.overdueCount}`,d=o.overdueCount>0?"#b67812":"#16866a";return`
        <div class="hbar-row ${o.drillDownUrl?"is-clickable":""}"
             tabindex="0"
             role="${o.drillDownUrl?"link":"listitem"}"
             aria-label="${i(`${o.coordinatorName}: ${r}, ${o.approvedCount} of ${o.assessmentCount} approved, ${o.overdueCount} overdue`)}"
             data-tooltip="${i(s)}"
             ${o.drillDownUrl?`data-href="${i(o.drillDownUrl)}"`:""}>
          <div class="hbar-head">
            <span>
              <strong>${i(o.coordinatorName)}</strong>
              <span class="subtle small"> · ${i(o.branchName)} · ${o.scheduledTasksCount} task(s)</span>
            </span>
            <span>
              <strong>${r}</strong>
              <span class="subtle small">(${o.approvedCount}/${o.assessmentCount})</span>
              ${o.overdueCount>0?`<span class="tag red" style="margin-left:4px;">${o.overdueCount} overdue</span>`:""}
            </span>
          </div>
          <div class="progress">
            <b style="width:${Math.min(100,Math.max(0,n))}%; background:${d};"></b>
          </div>
        </div>
      `}).join("");c.innerHTML=`<div class="hbar-list" role="list">${e}</div>`,T(c)}function F(c,t,e,o){if(!t||t.length===0||e===0){k(c,o);return}const n=t.filter(s=>s.count>0).map(s=>{const d=s.count/e*100,h=g(s.percentage,1),u=`<strong>${i(s.label)}</strong><br/>${s.count} of ${e} (${h})`;return`<div class="stack-bar-slice" style="width:${d.toFixed(2)}%; background:${i(s.color)};"
        tabindex="0" role="button" aria-label="${i(`${s.label}: ${s.count} of ${e} (${h})`)}"
        data-tooltip="${i(u)}"
        ${s.drillDownUrl?`data-href="${i(s.drillDownUrl)}"`:""}></div>`}).join(""),r=t.map(s=>{const d=g(s.percentage,1),h=`<strong>${i(s.label)}</strong><br/>${s.count} of ${e} (${d})`;return`
        <div class="chart-legend-row ${s.drillDownUrl?"is-clickable":""}"
             tabindex="0"
             role="${s.drillDownUrl?"link":"listitem"}"
             data-tooltip="${i(h)}"
             ${s.drillDownUrl?`data-href="${i(s.drillDownUrl)}"`:""}>
          <span class="chart-legend-label">
            <span class="chart-swatch" style="background:${i(s.color)};"></span>
            <span>${i(s.label)}</span>
          </span>
          <span class="chart-legend-val"><strong>${s.count}</strong> <span class="subtle small">(${d})</span></span>
        </div>
      `}).join("");c.innerHTML=`
    <div class="stack-bar-track" role="group" aria-label="Status breakdown">${n}</div>
    <div class="chart-legend-list" role="list" style="margin-top:12px;">${r}</div>
  `,T(c)}function G(c,t){if(!t||t.every(n=>n.totalCount===0)){k(c,"No corrective actions found for this period");return}const e=Math.max(1,...t.map(n=>n.totalCount)),o=t.map(n=>{const r=n.totalCount/e*100,s=`<strong>${i(n.priority)} Priority</strong><br/>Total: ${n.totalCount} · Open: ${n.openCount} · In Progress: ${n.inProgressCount} · Awaiting Verify: ${n.awaitingVerificationCount} · Returned: ${n.returnedForWorkCount} · Closed: ${n.closedCount} · Overdue: ${n.overdueCount}`,d=n.priority==="Critical"?"#bf4351":n.priority==="High"?"#b67812":n.priority==="Medium"?"#2863e6":"#6c7890";return`
        <div class="hbar-row is-clickable" tabindex="0" role="link" data-tooltip="${i(s)}" data-href="/corrective-actions?priority=${encodeURIComponent(n.priority)}">
          <div class="hbar-head">
            <span><strong>${i(n.priority)}</strong></span>
            <span>
              <strong>${n.totalCount}</strong>
              <span class="subtle small"> · ${n.closedCount} closed</span>
              ${n.overdueCount>0?`<span class="tag red" style="margin-left:4px;">${n.overdueCount} overdue</span>`:""}
            </span>
          </div>
          <div class="progress">
            <b style="width:${r.toFixed(1)}%; background:${d};"></b>
          </div>
        </div>
      `}).join("");c.innerHTML=`<div class="hbar-list" role="list">${o}</div>`,T(c)}function H(c,t,e="completion"){if(!t||!t.schools||t.schools.length===0){k(c,"No authorized school data for this period");return}const o=[...t.schools].sort((s,d)=>e==="score"?(d.averageApprovedScore??-1)-(s.averageApprovedScore??-1):e==="overdue"?d.overdueAssessmentsCount-s.overdueAssessmentsCount:(d.completionRate??-1)-(s.completionRate??-1)),n=Math.max(1,...o.map(s=>s.overdueAssessmentsCount)),r=o.map(s=>{const d=e==="score"?s.averageApprovedScore??0:e==="overdue"?s.overdueAssessmentsCount/n*100:s.completionRate??0,h=e==="score"?g(s.averageApprovedScore,2):e==="overdue"?`${s.overdueAssessmentsCount} overdue`:g(s.completionRate,1),u=e==="overdue"?s.overdueAssessmentsCount>0?"#bf4351":"#16866a":e==="score"?"#7556b7":"#2863e6",v=s.assessmentCount>0&&s.assessmentCount<5?' <span class="tag amber" title="Fewer than 5 assessments">Small sample</span>':"",p=`<strong>${i(s.schoolName)}</strong> (${s.branchCount} campus/es)<br/>Completion: ${g(s.completionRate,1)} (${s.approvedCount}/${s.assessmentCount})<br/>Avg Approved Score: ${g(s.averageApprovedScore,2)} (${s.scoredAssessmentsCount} scored)<br/>Overdue Assessments: ${s.overdueAssessmentsCount} · Open Actions: ${s.openCorrectiveActionsCount}`;return`
        <div class="hbar-row ${s.drillDownUrl?"is-clickable":""}"
             tabindex="0"
             role="${s.drillDownUrl?"link":"listitem"}"
             data-tooltip="${i(p)}"
             ${s.drillDownUrl?`data-href="${i(s.drillDownUrl)}"`:""}>
          <div class="hbar-head">
            <span><strong>${i(s.schoolName)}</strong>${v}</span>
            <span><strong>${h}</strong> <span class="subtle small">(${s.assessmentCount} assessments)</span></span>
          </div>
          <div class="progress">
            <b style="width:${Math.min(100,Math.max(0,d)).toFixed(1)}%; background:${u};"></b>
          </div>
        </div>
      `}).join("");c.innerHTML=`<div class="hbar-list" role="list">${r}</div>`,T(c)}class J{constructor(t){S(this,"root");S(this,"abortCtrl",null);S(this,"requestSeq",0);S(this,"currentData",null);S(this,"schoolSortMetric","completion");this.root=t}init(){const t=document.getElementById("analytics-initial-data");if(t&&t.textContent)try{this.currentData=JSON.parse(t.textContent),this.renderCharts(this.currentData)}catch(e){console.warn("Failed to parse initial analytics payload",e)}this.bindControls()}bindControls(){const t=this.root.querySelector("#analytics-filter-form"),e=this.root.querySelector("#btn-refresh-analytics"),o=this.root.querySelector("#btn-clear-analytics"),n=this.root.querySelector("#ana-date-from"),r=this.root.querySelector("#ana-date-to"),s=this.root.querySelector("#ana-school"),d=this.root.querySelector("#ana-branch"),h=this.root.querySelector("#ana-grade"),u=this.root.querySelector("#ana-section");t&&t.addEventListener("submit",v=>{v.preventDefault(),this.fetchAndUpdate(!1)}),e&&e.addEventListener("click",()=>{this.fetchAndUpdate(!0)}),o&&o.addEventListener("click",()=>{if(t){t.querySelectorAll('input[type="date"]').forEach(p=>p.value=""),t.querySelectorAll("select").forEach(p=>{p.selectedIndex=0});const v=t.querySelector("#ana-granularity");v&&(v.value="month")}this.syncCascadingBranchOptions(),this.syncCascadingSectionOptions(),this.fetchAndUpdate(!1)}),this.root.querySelectorAll("[data-date-preset]").forEach(v=>{v.addEventListener("click",()=>{const p=v.getAttribute("data-date-preset"),f=v.getAttribute("data-local-today")||new Date().toISOString().slice(0,10);if(!(!n||!r)){if(p==="month")n.value=`${f.slice(0,7)}-01`,r.value=f;else if(p==="30d"){const a=new Date(f+"T00:00:00");a.setDate(a.getDate()-29),n.value=a.toISOString().slice(0,10),r.value=f}else p==="all"&&(n.value="",r.value="");this.fetchAndUpdate(!1)}})}),s&&d&&s.addEventListener("change",()=>this.syncCascadingBranchOptions()),h&&u&&h.addEventListener("change",()=>this.syncCascadingSectionOptions()),this.root.querySelectorAll("[data-school-sort]").forEach(v=>{v.addEventListener("click",()=>{const p=v.getAttribute("data-school-sort");if(p){this.schoolSortMetric=p,this.root.querySelectorAll("[data-school-sort]").forEach(a=>a.classList.remove("primary")),v.classList.add("primary");const f=this.root.querySelector("#chart-school-comparison");f&&this.currentData&&H(f,this.currentData.schoolComparison,this.schoolSortMetric)}})})}syncCascadingBranchOptions(){var n;const t=this.root.querySelector("#ana-school"),e=this.root.querySelector("#ana-branch");if(!t||!e)return;const o=t.value;Array.from(e.options).forEach(r=>{const s=r.getAttribute("data-parent-id");!r.value||!o||!s?r.hidden=!1:r.hidden=s!==o}),(n=e.selectedOptions[0])!=null&&n.hidden&&(e.value="")}syncCascadingSectionOptions(){var n;const t=this.root.querySelector("#ana-grade"),e=this.root.querySelector("#ana-section");if(!t||!e)return;const o=t.value;Array.from(e.options).forEach(r=>{const s=r.getAttribute("data-parent-id");!r.value||!o||!s?r.hidden=!1:r.hidden=s!==o}),(n=e.selectedOptions[0])!=null&&n.hidden&&(e.value="")}showError(t){const e=this.root.querySelector("#analytics-error-banner");e&&(t?(e.hidden=!1,e.innerHTML=`<b>Unable to update analytics:</b> ${i(t)}`):(e.hidden=!0,e.textContent=""))}buildQueryString(){const t=this.root.querySelector("#analytics-filter-form");if(!t)return{qs:"",validationError:null};const e=new FormData(t),o=(e.get("dateFrom")||"").trim(),n=(e.get("dateTo")||"").trim();if(o&&n&&o>n)return{qs:"",validationError:"From Date cannot be later than To Date."};const r=new URLSearchParams;return e.forEach((s,d)=>{const h=String(s).trim();h&&r.set(d,h)}),{qs:r.toString(),validationError:null}}async fetchAndUpdate(t){const{qs:e,validationError:o}=this.buildQueryString();if(o){this.showError(o);return}this.showError(null),this.abortCtrl&&this.abortCtrl.abort(),this.abortCtrl=new AbortController;const n=++this.requestSeq,r=this.root.querySelector("#btn-refresh-analytics"),s=this.root.querySelector("#btn-apply-analytics"),d=this.root.querySelector("#analytics-loading-indicator"),h=this.root.getAttribute("data-analytics-endpoint")||"/analytics/data";r&&(r.disabled=!0,r.textContent=t?"↻ Refreshing...":"↻ Refresh Data"),s&&(s.disabled=!0),d&&(d.hidden=!1);try{const u=e?`${h}?${e}`:h,v=await fetch(u,{method:"GET",headers:{Accept:"application/json","X-Requested-With":"XMLHttpRequest"},cache:"no-store",signal:this.abortCtrl.signal}),p=await v.json();if(n!==this.requestSeq)return;if(!v.ok||!p.success||!p.data){this.showError((p==null?void 0:p.message)||`Failed to load analytics (status ${v.status}).`);return}this.currentData=p.data,this.updateDom(this.currentData);const f=window.location.pathname,a=e?`${f}?${e}`:f;window.location.pathname+window.location.search!==a&&window.history.replaceState(null,"",a)}catch(u){if((u==null?void 0:u.name)==="AbortError"||n!==this.requestSeq)return;this.showError((u==null?void 0:u.message)||"Network error while refreshing analytics.")}finally{n===this.requestSeq&&(r&&(r.disabled=!1,r.textContent="↻ Refresh Data"),s&&(s.disabled=!1),d&&(d.hidden=!0))}}updateDom(t){const e=this.root.querySelector("#analytics-scope-summary"),o=this.root.querySelector("#analytics-period-summary"),n=this.root.querySelector("#analytics-session-summary"),r=this.root.querySelector("#analytics-last-updated");e&&(e.textContent=t.context.scopeSummary),o&&(o.textContent=t.context.periodSummary),n&&(n.textContent=t.context.sessionSummary),r&&(r.textContent=t.context.lastUpdatedDisplay);const s=this.root.querySelector("#analytics-kpi-grid");s&&(s.innerHTML=t.kpis.map(a=>{const b=a.tone==="green"?"var(--green)":a.tone==="blue"?"var(--blue)":a.tone==="amber"?"var(--amber)":a.tone==="red"?"var(--red)":a.tone==="purple"?"var(--purple)":"var(--ink)",l=a.drillDownUrl?`<a href="${i(a.drillDownUrl)}" class="card metric clickable">`:'<div class="card metric">',x=a.drillDownUrl?"</a>":"</div>";return`${l}
          <div class="k">${i(a.title)}</div>
          <div class="v" style="color:${b};">${i(a.valueDisplay)}</div>
          <div class="sub">${i(a.subtext)}</div>
        ${x}`}).join(""));const d=this.root.querySelector("#analytics-needs-attention");d&&(!t.needsAttention||t.needsAttention.length===0?d.innerHTML=`
          <div class="empty-state" style="padding:20px; text-align:center; color:var(--muted);">
            <strong>Nothing urgent right now</strong>
            <div class="subtle small" style="margin-top:4px;">All items in the selected period are on track.</div>
          </div>`:d.innerHTML=t.needsAttention.map(a=>`
            <div class="attention-row">
              <div class="attention-main">
                <div class="attention-cat">
                  <span class="tag ${a.tone==="red"?"red":a.tone==="blue"?"blue":a.tone==="purple"?"purple":"amber"}">${i(a.category)}</span>
                  ${a.dueLabel?`<span class="subtle small">${i(a.dueLabel)}</span>`:""}
                </div>
                <strong>${i(a.title)}</strong>
                <div class="subtle small">${i(a.detail)}</div>
              </div>
              <a href="${i(a.drillDownUrl)}" class="btn sm">${i(a.actionLabel)}</a>
            </div>
          `).join(""));const h=this.root.querySelector("#analytics-obs-summary");if(h&&t.teacherObservations){const a=t.teacherObservations;h.innerHTML=a.isTeacherSelfView?`<span>Released: <strong>${a.releasedCount}</strong></span> · <span>Acknowledged: <strong>${a.acknowledgedCount}</strong></span> · <span>Awaiting Ack: <strong>${a.releasedNotAcknowledgedCount}</strong></span> · <span>Avg Score: <strong>${g(a.averageApprovedScore,2)}</strong></span>`:`<span>Total: <strong>${a.totalObservationsCount}</strong></span> · <span>Approved: <strong>${a.approvedCount}</strong></span> · <span>Awaiting Release: <strong>${a.awaitingReleaseCount}</strong></span> · <span>Acknowledged: <strong>${a.acknowledgedCount}</strong></span> · <span>Avg Score: <strong>${g(a.averageApprovedScore,2)}</strong></span>`}const u=this.root.querySelector("#analytics-ca-summary");if(u&&t.correctiveActions){const a=t.correctiveActions;u.innerHTML=`<span>Total: <strong>${a.totalActionsCount}</strong></span> · <span>Open: <strong>${a.openCount}</strong></span> · <span>In Progress: <strong>${a.inProgressCount}</strong></span> · <span>Awaiting Verify: <strong>${a.awaitingVerificationCount}</strong></span> · <span>Returned: <strong>${a.returnedForWorkCount}</strong></span> · <span>Overdue: <strong style="color:${a.overdueOpenCount>0?"var(--red)":"inherit"};">${a.overdueOpenCount}</strong></span> · <span>Closure: <strong>${g(a.closureRate,1)}</strong> (${a.closedCount}/${a.eligibleForClosureCount})</span>`}const v=this.root.querySelector("#analytics-student-summary");if(v&&t.studentProgress){const a=t.studentProgress,b=(a.gradeSectionSummaries||[]).map(l=>`
        <tr>
          <td><strong>${i(l.gradeName)}</strong>${l.sectionName&&l.sectionName!=="-"?` · ${i(l.sectionName)}`:""}</td>
          <td>${l.scheduledTasksCount}</td>
          <td>${l.distinctStudentsAssessed}</td>
          <td><strong>${l.assessmentCount}</strong></td>
          <td><span class="tag green">${l.approvedCount}</span></td>
          <td>${l.overdueCount>0?`<span class="tag red">${l.overdueCount}</span>`:"0"}</td>
          <td>${g(l.completionRate,1)}</td>
          <td>${g(l.averageApprovedScore,2)}</td>
        </tr>
      `).join("");v.innerHTML=`
        <div class="analytics-mini-stats">
          <span>Tasks: <strong>${a.scheduledTasksCount}</strong></span>
          <span>Distinct Students: <strong>${a.distinctStudentsAssessed}</strong></span>
          <span>Individual Assessments: <strong>${a.assessmentCount}</strong></span>
          <span>Completion: <strong>${g(a.completionRate,1)}</strong> (${a.approvedCount}/${a.assessmentCount})</span>
          <span>Avg Score: <strong>${g(a.averageApprovedScore,2)}</strong></span>
        </div>
        ${b?`
          <div class="table-wrap" style="margin-top:10px;">
            <table class="tbl">
              <thead>
                <tr><th>Grade / Section</th><th>Tasks</th><th>Students</th><th>Assessments</th><th>Approved</th><th>Overdue</th><th>Completion</th><th>Avg Score</th></tr>
              </thead>
              <tbody>${b}</tbody>
            </table>
          </div>`:'<div class="chart-empty-state" style="padding:20px;"><div class="chart-empty-title">No student assessments for this period</div></div>'}
      `}const p=this.root.querySelector("#analytics-teacher-forms-summary");if(p&&t.teacherFormsProgress){const a=t.teacherFormsProgress,b=(a.recentItems||[]).map(l=>`
        <div class="attention-row">
          <div class="attention-main">
            <div class="attention-cat">
              <span class="tag ${l.status==="Draft"?l.isOverdue?"red":"amber":l.status==="Reviewed"?"green":"blue"}">${i(l.status)}</span>
              <span class="subtle small">${i(l.gradeSubjectLabel)}</span>
            </div>
            <strong>${i(l.title)}</strong>
            <div class="subtle small">${i(l.teacherName)}${l.dueDate?` · Due ${new Date(l.dueDate).toLocaleDateString()}`:""}</div>
          </div>
          <a href="${i(l.drillDownUrl)}" class="btn sm">${l.status==="Draft"?"Open →":"View →"}</a>
        </div>
      `).join("");p.innerHTML=`
        <div class="analytics-mini-stats">
          <span>Total Forms: <strong>${a.totalFormsCount}</strong></span>
          <span>Draft: <strong>${a.draftCount}</strong></span>
          <span>Submitted: <strong>${a.submittedCount}</strong></span>
          <span>Reviewed: <strong>${a.reviewedCount}</strong></span>
          <span>Overdue Drafts: <strong style="color:${a.overdueDraftCount>0?"var(--red)":"inherit"};">${a.overdueDraftCount}</strong></span>
          <span>Submission Rate: <strong>${g(a.submissionRate,1)}</strong> (${a.submittedCount+a.reviewedCount}/${a.totalFormsCount})</span>
        </div>
        <div class="subtle small" style="margin-top:8px;">${i(a.limitationNote)}</div>
        ${b?`<div style="margin-top:10px; display:flex; flex-direction:column; gap:8px;">${b}</div>`:""}
      `}const f=this.root.querySelector("#analytics-school-comparison-table");if(f&&t.schoolComparison){const a=t.schoolComparison;if(!a.schools||a.schools.length===0)f.innerHTML='<div class="subtle small">No authorized schools matched these filters.</div>';else{const b=a.schools.map(l=>`
          <tr>
            <td><strong>${i(l.schoolName)}</strong><div class="subtle small">${i(l.schoolCode)} · ${l.branchCount} campus(es)</div></td>
            <td><strong>${l.assessmentCount}</strong><div class="subtle small">${l.scheduledTasksCount} task(s)</div></td>
            <td><span class="tag green">${l.approvedCount}</span></td>
            <td>${g(l.completionRate,1)}</td>
            <td>${g(l.averageApprovedScore,2)}<div class="subtle small">${l.scoredAssessmentsCount} scored</div></td>
            <td>${l.overdueAssessmentsCount>0?`<span class="tag red">${l.overdueAssessmentsCount}</span>`:"0"}</td>
            <td>${l.openCorrectiveActionsCount}${l.overdueCorrectiveActionsCount>0?` <span class="tag red">${l.overdueCorrectiveActionsCount} overdue</span>`:""}</td>
            <td>${l.drillDownUrl?`<a href="${i(l.drillDownUrl)}" class="btn sm">Drill Down →</a>`:""}</td>
          </tr>
        `).join("");f.innerHTML=`
          <div class="table-wrap">
            <table class="tbl">
              <thead>
                <tr><th>School</th><th>Assessments</th><th>Approved</th><th>Completion</th><th>Avg Score</th><th>Overdue</th><th>Open Actions</th><th></th></tr>
              </thead>
              <tbody>${b}</tbody>
            </table>
          </div>
        `}}this.renderCharts(t)}renderCharts(t){const e=this.root.querySelector("#chart-status-distribution");e&&_(e,t.assessmentStatusDistribution);const o=this.root.querySelector("#chart-completion-trend");o&&V(o,t.completionTrend);const n=this.root.querySelector("#chart-coordinator-workload");n&&z(n,t.coordinatorComparison);const r=this.root.querySelector("#chart-observation-status");r&&t.teacherObservations&&F(r,t.teacherObservations.statusSegments,t.teacherObservations.isTeacherSelfView?t.teacherObservations.releasedCount:t.teacherObservations.totalObservationsCount,"No teacher observations found for this period");const s=this.root.querySelector("#chart-corrective-status");s&&t.correctiveActions&&F(s,t.correctiveActions.statusSegments,t.correctiveActions.totalActionsCount,"No corrective actions found for this period");const d=this.root.querySelector("#chart-corrective-priority");d&&t.correctiveActions&&G(d,t.correctiveActions.priorityBreakdown);const h=this.root.querySelector("#chart-school-comparison");h&&t.schoolComparison&&H(h,t.schoolComparison,this.schoolSortMetric)}}function Q(){document.querySelectorAll("[data-dashboard-analytics-root]").forEach(t=>{new J(t).init()})}const O={overview:"/dashboard",dashboard:"/dashboard",platform:"/platform","org-dashboard":"/organization/dashboard",tasks:"/tasks",calendar:"/calendar",assessments:"/assessments",teacherForms:"/teacher-forms",observations:"/observations",academic:"/academic",students:"/students",directory:"/staff",staff:"/staff",templates:"/templates",assignments:"/assignments",reviews:"/reviews",actions:"/corrective-actions","corrective-actions":"/corrective-actions",reports:"/reports",insights:"/analytics",analytics:"/analytics",notifications:"/notifications",settings:"/settings",audit:"/audit",tenants:"/platform/organizations",packages:"/platform/packages",subscriptions:"/platform/subscriptions"};class j{constructor(){S(this,"currentRole","Principal");S(this,"currentPage","overview");S(this,"isPhoneMode",!1);S(this,"isInitialized",!1)}init(){if(this.isInitialized)return;this.isInitialized=!0,console.log("✦ EduScope Academic Monitoring Client Initialized");const t=window.EDUSCOPE_ACTIVE_MODULE;if(t&&typeof t=="string")this.currentPage=t;else{const o=window.location.pathname.toLowerCase();for(const[n,r]of Object.entries(O))if(o===r||r!=="/dashboard"&&o.startsWith(r+"/")){this.currentPage=n;break}}const e=window.EDUSCOPE_USER_ROLE;e&&typeof e=="string"&&(this.currentRole=e),this.bindEvents(),this.updateActiveNavState(),this.checkSession(),Q()}bindEvents(){const t=document.getElementById("btn-phone-toggle");t&&t.addEventListener("click",()=>{this.isPhoneMode=!this.isPhoneMode,document.body.classList.toggle("phone-mode",this.isPhoneMode),t.textContent=this.isPhoneMode?"▣ Desktop":"▯ Phone Preview",A(this.isPhoneMode?"Phone preview mode activated":"Desktop view restored")});const e=document.getElementById("btn-menu-toggle"),o=document.querySelector(".sidebar"),n=document.getElementById("sidebar-overlay");e&&o&&e.addEventListener("click",()=>{const r=o.classList.toggle("open");n&&n.classList.toggle("active",r)}),n&&o&&n.addEventListener("click",()=>{o.classList.remove("open"),n.classList.remove("active")}),document.addEventListener("click",r=>{const s=r.target.closest("[data-page]");if(s){o&&o.classList.remove("open"),n&&n.classList.remove("active");const d=r.target.closest("a"),h=d==null?void 0:d.getAttribute("href");if(h&&h!=="#"&&!h.startsWith("javascript:"))return;const u=s.getAttribute("data-page");u&&(r.preventDefault(),this.navigateTo(u))}}),document.addEventListener("click",r=>{const s=r.target.closest(".academic-tab-btn");if(s){const d=s.getAttribute("data-academic-tab");d&&(r.preventDefault(),this.switchAcademicTab(d))}})}navigateTo(t){const e=O[t]||`/${t}`,o=window.location.pathname.toLowerCase();if(!(o===e||o==="/"&&e==="/dashboard")){window.location.href=e;return}this.currentPage=t,this.updateActiveNavState();const r=document.querySelectorAll(".module-view");if(r.length>1){r.forEach(h=>{h.classList.add("hidden")});const d=document.getElementById(`view-${t}`);d?d.classList.remove("hidden"):console.warn(`View #view-${t} not found in DOM`)}const s=document.querySelector(".main");s&&(s.scrollTop=0),window.scrollTo({top:0,behavior:"smooth"})}switchAcademicTab(t){document.querySelectorAll(".academic-tab-btn").forEach(o=>{o.getAttribute("data-academic-tab")===t?o.classList.add("active"):o.classList.remove("active")}),document.querySelectorAll(".academic-tab-content").forEach(o=>{o.classList.add("hidden")});const e=document.getElementById(`academic-tab-${t}`);e&&e.classList.remove("hidden")}updateActiveNavState(){document.querySelectorAll(".nav-btn").forEach(t=>{t.getAttribute("data-page")===this.currentPage?t.classList.add("active"):t.classList.remove("active")}),document.querySelectorAll(".bottom-nav button, .bottom-nav a").forEach(t=>{t.getAttribute("data-page")===this.currentPage?t.classList.add("active"):t.classList.remove("active")})}filterNavigationByRole(){this.updateActiveNavState()}showToast(t,e){A(t,e)}openModal(t,e,o){U(t,e,o)}closeModal(){D()}async checkSession(){var n;const t=document.getElementById("api-status-dot"),e=document.getElementById("api-status-text");try{const r=performance.now(),s=await $.get("/api/v1/health"),d=Math.round(performance.now()-r);s.success&&((n=s.data)==null?void 0:n.status)==="Healthy"?(console.log(`✓ API health verified in ${d}ms:`,s.data),t&&(t.style.background="#16866a"),e&&(e.textContent=`API Online (${d}ms)`)):(t&&(t.style.background="#bf4351"),e&&(e.textContent="API Degraded"))}catch(r){console.warn("API health check error:",r),t&&(t.style.background="#bf4351"),e&&(e.textContent="API Offline")}const o=document.getElementById("btn-api-status");o&&!o.hasAttribute("data-bound")&&(o.setAttribute("data-bound","true"),o.addEventListener("click",()=>this.runApiSmokeTest()))}async runApiSmokeTest(){var s,d,h,u,v;const t=$.getBaseUrl()||window.location.origin;U("Live API & Backend Connectivity Smoke Test",`
      <div style="font-family: monospace; font-size: 13px; line-height: 1.6;">
        <div class="callout" style="margin-bottom: 15px;">
          <b>Target API Endpoint:</b> <a href="${t}/api/v1/health" target="_blank">${t}</a><br>
          <b>Client Runtime:</b> Browser Fetch + JWT Bearer Token Storage<br>
          <b>Database Target:</b> Microsoft SQL Server (EduScopeDb)
        </div>

        <div id="smoke-step-health" style="margin: 10px 0; padding: 10px; border-radius: 8px; background: #f8faff; border: 1px solid #e2ebf8;">
          ⏳ <b>Step 1: Health Check</b> (GET /api/v1/health)...
        </div>
        <div id="smoke-step-login" style="margin: 10px 0; padding: 10px; border-radius: 8px; background: #f8faff; border: 1px solid #e2ebf8;">
          ⏳ <b>Step 2: Database Authentication</b> (POST /api/v1/auth/login)...
        </div>
        <div id="smoke-step-me" style="margin: 10px 0; padding: 10px; border-radius: 8px; background: #f8faff; border: 1px solid #e2ebf8;">
          ⏳ <b>Step 3: Authenticated Claims Verification</b> (GET /api/v1/auth/me)...
        </div>

        <div id="smoke-summary" style="margin-top: 15px;"></div>
      </div>
      `,'<button class="btn sm" id="btn-rerun-smoke">Re-run Tests</button><button class="btn sm primary" onclick="EduScope.closeModal()">Close</button>'),(s=document.getElementById("btn-rerun-smoke"))==null||s.addEventListener("click",()=>this.runApiSmokeTest());const e=document.getElementById("smoke-step-health"),o=document.getElementById("smoke-step-login"),n=document.getElementById("smoke-step-me"),r=document.getElementById("smoke-summary");try{const p=performance.now(),f=await $.get("/api/v1/health"),a=Math.round(performance.now()-p);if(f.success)e&&(e.style.background="#eaf7f2",e.style.borderColor="#b7e4d2",e.innerHTML=`✅ <b>Step 1: Health Check Passed (${a}ms)</b><br><small style="color:#16866a">Status: ${(d=f.data)==null?void 0:d.status} | Version: ${(h=f.data)==null?void 0:h.version} | Environment: ${(u=f.data)==null?void 0:u.environment}</small>`);else{e&&(e.style.background="#fef0f1",e.innerHTML=`❌ <b>Step 1: Health Check Failed</b><br><small style="color:#bf4351">${f.message}</small>`);return}const b=performance.now(),l=await $.post("/api/v1/auth/login",{email:"nadia@greenfield.edu.pk",password:"Password123!"}),x=Math.round(performance.now()-b);if(l.success&&((v=l.data)!=null&&v.token))$.setToken(l.data.token),o&&(o.style.background="#eaf7f2",o.style.borderColor="#b7e4d2",o.innerHTML=`✅ <b>Step 2: Database Authentication Passed (${x}ms)</b><br><small style="color:#16866a">Authenticated User: ${l.data.user.fullName} (${l.data.user.email}) | Role: ${l.data.user.role} | Tenant: ${l.data.user.tenantName}</small>`);else{o&&(o.style.background="#fef0f1",o.innerHTML=`❌ <b>Step 2: Login Failed</b><br><small style="color:#bf4351">${l.message}</small>`);return}const M=performance.now(),E=await $.get("/api/v1/auth/me"),R=Math.round(performance.now()-M);E.success&&E.data?(n&&(n.style.background="#eaf7f2",n.style.borderColor="#b7e4d2",n.innerHTML=`✅ <b>Step 3: Protected Claims Verification Passed (${R}ms)</b><br><small style="color:#16866a">JWT Token Validated by Server | Subject: ${E.data.fullName} | User ID: ${E.data.id}</small>`),r&&(r.innerHTML=`
            <div style="padding: 12px; background: #eaf7f2; border: 1px solid #16866a; border-radius: 10px; color: #16866a; font-weight: bold; text-align: center;">
              🎉 Live API-to-Web Communication Verified End-to-End!<br>
              <span style="font-size: 11px; font-weight: normal;">Browser Fetch ↔ Web API (HTTPS) ↔ ASP.NET Identity ↔ SQL Server ↔ JWT Authorizer</span>
            </div>
          `)):n&&(n.style.background="#fef0f1",n.innerHTML=`❌ <b>Step 3: Protected Authorization Check Failed</b><br><small style="color:#bf4351">${E.message}</small>`)}catch(p){r&&(r.innerHTML=`<div class="tag red">Smoke test failed with unexpected exception: ${p.message}</div>`)}}}const q=new j;return window.EduScope=q,typeof document<"u"&&(document.readyState==="loading"?document.addEventListener("DOMContentLoaded",()=>{q.init()}):q.init()),C.EduScopeApp=j,C.PAGE_ROUTES=O,C.default=q,Object.defineProperties(C,{__esModule:{value:!0},[Symbol.toStringTag]:{value:"Module"}}),C})({});
