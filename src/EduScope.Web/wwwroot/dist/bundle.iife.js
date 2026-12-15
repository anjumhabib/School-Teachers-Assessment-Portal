var EduScopeBundle=(function(w){"use strict";var at=Object.defineProperty;var rt=(w,$,x)=>$ in w?at(w,$,{enumerable:!0,configurable:!0,writable:!0,value:x}):w[$]=x;var S=(w,$,x)=>rt(w,typeof $!="symbol"?$+"":$,x);class ${static setToken(t){this.token=t,typeof localStorage<"u"&&(t?localStorage.setItem("eduscope_token",t):localStorage.removeItem("eduscope_token"))}static getToken(){return this.token?this.token:typeof localStorage<"u"?localStorage.getItem("eduscope_token"):null}static getBaseUrl(){return typeof window<"u"&&window.EDUSCOPE_API_BASE?window.EDUSCOPE_API_BASE:""}static getFullUrl(t){if(t.startsWith("http://")||t.startsWith("https://"))return t;const e=this.getBaseUrl().replace(/\/+$/,""),o=t.startsWith("/")?t:`/${t}`;return e?`${e}${o}`:o}static async request(t,e={}){const o={"Content-Type":"application/json",Accept:"application/json",...e.headers||{}},n=this.getToken();n&&(o.Authorization=`Bearer ${n}`);const r=this.getFullUrl(t);try{const s=await fetch(r,{...e,headers:o});return s.status===204?{success:!0,data:null,message:null,errors:null,correlationId:null}:await s.json()}catch(s){return{success:!1,data:null,message:s.message||"Network communication error occurred.",errors:null,correlationId:null}}}static get(t){return this.request(t,{method:"GET"})}static post(t,e){return this.request(t,{method:"POST",body:JSON.stringify(e)})}static put(t,e){return this.request(t,{method:"PUT",body:JSON.stringify(e)})}static delete(t){return this.request(t,{method:"DELETE"})}}S($,"token",typeof localStorage<"u"?localStorage.getItem("eduscope_token"):null);function x(i,t=3200){let e=document.getElementById("toast");e||(e=document.createElement("div"),e.id="toast",e.className="toast",document.body.appendChild(e)),e.textContent=i,e.style.display="block",setTimeout(()=>{e&&(e.style.display="none")},t)}function U(i,t,e=""){var n;M();const o=document.createElement("div");o.id="active-modal-cover",o.className="modal-cover",o.innerHTML=`
    <div class="modal">
      <div class="modal-h">
        <h3 class="section-title">${i}</h3>
        <button class="btn sm" id="btn-close-modal">✕</button>
      </div>
      <div class="modal-b">${t}</div>
      ${e?`<div class="modal-f">${e}</div>`:""}
    </div>
  `,document.body.appendChild(o),(n=document.getElementById("btn-close-modal"))==null||n.addEventListener("click",M),o.addEventListener("click",r=>{r.target===o&&M()})}function M(){const i=document.getElementById("active-modal-cover");i&&i.remove()}function c(i){return String(i??"").replace(/&/g,"&amp;").replace(/</g,"&lt;").replace(/>/g,"&gt;").replace(/"/g,"&quot;").replace(/'/g,"&#39;")}function b(i,t=1){return i==null||Number.isNaN(i)?"N/A":`${Number(i).toFixed(t).replace(/\.0+$/,"").replace(/(\.\d*[1-9])0+$/,"$1")}%`}function _(){let i=document.getElementById("eduscope-chart-tooltip");return i||(i=document.createElement("div"),i.id="eduscope-chart-tooltip",i.className="chart-tooltip",i.setAttribute("role","status"),i.setAttribute("aria-live","polite"),i.hidden=!0,document.body.appendChild(i)),i}function N(i,t){const e=_();e.innerHTML=t,e.hidden=!1;const o=i.getBoundingClientRect(),n=window.scrollX||document.documentElement.scrollLeft,r=window.scrollY||document.documentElement.scrollTop,s=Math.max(8,o.top+r-e.offsetHeight-8),u=Math.min(Math.max(8,o.left+n+o.width/2-e.offsetWidth/2),(document.documentElement.clientWidth||window.innerWidth)+n-e.offsetWidth-12);e.style.top=`${s}px`,e.style.left=`${u}px`}function H(){const i=document.getElementById("eduscope-chart-tooltip");i&&(i.hidden=!0)}function D(i){i.querySelectorAll("[data-tooltip]").forEach(e=>{const o=e.getAttribute("data-tooltip")||"",n=e.getAttribute("data-href");e.addEventListener("mouseenter",()=>N(e,o)),e.addEventListener("mouseleave",H),e.addEventListener("focus",()=>N(e,o)),e.addEventListener("blur",H),n&&(e.style.cursor="pointer",e.addEventListener("click",()=>{window.location.href=n}),e.addEventListener("keydown",r=>{(r.key==="Enter"||r.key===" ")&&(r.preventDefault(),window.location.href=n)}))})}function T(i,t="No data for this period"){i.innerHTML=`
    <div class="chart-empty-state" role="status">
      <div class="chart-empty-icon" aria-hidden="true">◔</div>
      <div class="chart-empty-title">${c(t)}</div>
      <div class="subtle small">Adjust date range, academic session, or filters to inspect another cohort.</div>
    </div>
  `}function z(i,t){if(!t||t.totalAssessmentsCount===0){T(i,"No assessments found for this period");return}const e=t.totalAssessmentsCount,o=t.segments.filter(p=>p.count>0),n=58,r=2*Math.PI*n;let s=0;const u=o.map(p=>{const f=p.count/e,l=Math.max(f*r,2),h=-s*r;s+=f;const a=b(p.percentage,1),g=`<strong>${c(p.label)}</strong><br/>${p.count} of ${e} assessment(s) (${a})`,d=`${p.label}: ${p.count} of ${e} (${a})`;return`<circle cx="80" cy="80" r="${n}" fill="none" stroke="${c(p.color)}" stroke-width="20"
        stroke-dasharray="${l.toFixed(2)} ${r.toFixed(2)}"
        stroke-dashoffset="${h.toFixed(2)}"
        tabindex="0" role="button" aria-label="${c(d)}"
        data-tooltip="${c(g)}"
        ${p.drillDownUrl?`data-href="${c(p.drillDownUrl)}"`:""}
        class="chart-focusable" />`}).join(""),m=t.segments.map(p=>{const f=b(p.percentage,1),l=`<strong>${c(p.label)}</strong><br/>${p.count} of ${e} (${f})`;return`
        <div class="chart-legend-row ${p.drillDownUrl?"is-clickable":""}"
             tabindex="0"
             role="${p.drillDownUrl?"link":"listitem"}"
             aria-label="${c(`${p.label}: ${p.count} of ${e} (${f})`)}"
             data-tooltip="${c(l)}"
             ${p.drillDownUrl?`data-href="${c(p.drillDownUrl)}"`:""}>
          <span class="chart-legend-label">
            <span class="chart-swatch" style="background:${c(p.color)};"></span>
            <span>${c(p.label)}</span>
          </span>
          <span class="chart-legend-val">
            <strong>${p.count}</strong>
            <span class="subtle small">(${f})</span>
          </span>
        </div>
      `}).join("");i.innerHTML=`
    <div class="chart-donut-layout">
      <div class="chart-donut-svg-wrap">
        <svg viewBox="0 0 160 160" class="chart-donut-svg" role="img" aria-label="${c(t.title)}: ${e} total assessments, ${t.approvedCount} approved (${b(t.completionRate,1)})">
          <title>${c(t.title)}</title>
          <desc>${t.approvedCount} approved out of ${e} individual assessments across ${t.scheduledTasksCount} scheduled tasks.</desc>
          <g transform="rotate(-90 80 80)">
            <circle cx="80" cy="80" r="${n}" fill="none" stroke="#eef2f8" stroke-width="20" />
            ${u}
          </g>
          <text x="80" y="75" text-anchor="middle" class="chart-donut-center-num">${e}</text>
          <text x="80" y="94" text-anchor="middle" class="chart-donut-center-sub">Assessments</text>
        </svg>
      </div>
      <div class="chart-legend-list" role="list">
        ${m}
      </div>
    </div>
    <div class="chart-meta-foot">
      <span>Grain: ${c(t.grainLabel)} · ${t.scheduledTasksCount} scheduled task(s)${t.cancelledTasksCount>0?` (${t.cancelledTasksCount} cancelled excluded)`:""}</span>
      <span>Completion: <strong>${b(t.completionRate,1)}</strong> (${t.approvedCount} / ${e})</span>
    </div>
  `,D(i)}function G(i,t){if(!t||!t.buckets||t.buckets.length===0){T(i,"No data for this period");return}if(!t.buckets.some(v=>v.eligibleAssessmentsCount>0||v.approvalEventsCount>0)){T(i,"No data for this period");return}const o=t.buckets,n=640,r=230,s=44,u=20,m=18,p=42,f=n-s-u,l=r-m-p,h=[0,25,50,75,100].map(v=>{const y=m+l-v/100*l;return`
        <line x1="${s}" y1="${y.toFixed(1)}" x2="${n-u}" y2="${y.toFixed(1)}" stroke="#e7ebf2" stroke-dasharray="3 3" />
        <text x="${s-8}" y="${(y+4).toFixed(1)}" text-anchor="end" class="chart-axis-text">${v}%</text>
      `}).join(""),a=o.length,g=v=>a===1?s+f/2:s+v*f/(a-1),d=[];o.forEach((v,y)=>{if(v.completionRate!==null&&v.completionRate!==void 0){const q=g(y),E=m+l-Math.min(100,Math.max(0,v.completionRate))/100*l;d.push({x:q,y:E,b:v})}});const C=d.length>1?d.map((v,y)=>`${y===0?"M":"L"}${v.x.toFixed(1)} ${v.y.toFixed(1)}`).join(" "):"",L=d.length>1?`${C} L${d[d.length-1].x.toFixed(1)} ${(m+l).toFixed(1)} L${d[0].x.toFixed(1)} ${(m+l).toFixed(1)} Z`:"",A=Math.max(1,...o.map(v=>v.approvalEventsCount)),O=o.map((v,y)=>{if(v.approvalEventsCount<=0)return"";const q=g(y),E=Math.max(4,v.approvalEventsCount/A*(l*.35)),R=Math.min(18,Math.max(8,f/Math.max(a*2.5,6))),I=m+l-E;return`<rect x="${(q-R/2).toFixed(1)}" y="${I.toFixed(1)}" width="${R.toFixed(1)}" height="${E.toFixed(1)}" rx="3" fill="#dbe6ff" />`}).join(""),K=a>10?Math.ceil(a/8):1,tt=o.map((v,y)=>y%K!==0&&y!==a-1?"":`<text x="${g(y).toFixed(1)}" y="${r-14}" text-anchor="middle" class="chart-axis-text">${c(v.label)}</text>`).join(""),et=o.map((v,y)=>{const q=g(y),E=v.completionRate!==null&&v.completionRate!==void 0,R=E?m+l-Math.min(100,Math.max(0,v.completionRate))/100*l:m+l,I=b(v.completionRate,1),ot=b(v.averageApprovedScore,2),st=`<strong>${c(v.label)}</strong><br/>Cohort Completion: <strong>${I}</strong> (${v.finallyApprovedCount} / ${v.eligibleAssessmentsCount})<br/>Avg Approved Score: ${ot}<br/>Approval Events in Period: ${v.approvalEventsCount}`,nt=`${v.label}: completion ${I} (${v.finallyApprovedCount} of ${v.eligibleAssessmentsCount}), approval events ${v.approvalEventsCount}`;return`<circle cx="${q.toFixed(1)}" cy="${R.toFixed(1)}" r="${E?5:3.5}"
        fill="${E?"#2863e6":"#94a3b8"}" stroke="#ffffff" stroke-width="2"
        tabindex="0" role="button" aria-label="${c(nt)}"
        data-tooltip="${c(st)}" class="chart-focusable" />`}).join("");i.innerHTML=`
    <div class="chart-svg-scroll">
      <svg viewBox="0 0 ${n} ${r}" class="chart-line-svg" role="img" aria-label="${c(t.title)}">
        <title>${c(t.title)}</title>
        <desc>${c(t.cohortDateBasisLabel)}</desc>
        ${h}
        ${O}
        ${L?`<path d="${L}" fill="rgba(40,99,230,0.09)" />`:""}
        ${C?`<path d="${C}" fill="none" stroke="#2863e6" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round" />`:""}
        ${et}
        ${tt}
      </svg>
    </div>
    <div class="chart-inline-legend">
      <span><span class="chart-swatch" style="background:#2863e6;"></span> Cohort Completion Rate (%) — ScheduledDate</span>
      <span><span class="chart-swatch" style="background:#dbe6ff; border:1px solid #93b4f5;"></span> Approval Decision Events (AssessmentApprovalHistory)</span>
    </div>
  `,D(i)}function X(i,t){if(!t||!t.items||t.items.length===0){T(i,"No coordinator workload data for this period");return}const e=t.items.map(o=>{const n=o.completionRate??0,r=b(o.completionRate,1),s=`<strong>${c(o.coordinatorName)}</strong> (${c(o.branchName)})<br/>Completion: <strong>${r}</strong> (${o.approvedCount} / ${o.assessmentCount})<br/>Submitted: ${o.submittedAwaitingReviewCount} · Pending: ${o.pendingCount} · Returned: ${o.returnedCount} · Overdue: ${o.overdueCount}`,u=o.overdueCount>0?"#b67812":"#16866a";return`
        <div class="hbar-row ${o.drillDownUrl?"is-clickable":""}"
             tabindex="0"
             role="${o.drillDownUrl?"link":"listitem"}"
             aria-label="${c(`${o.coordinatorName}: ${r}, ${o.approvedCount} of ${o.assessmentCount} approved, ${o.overdueCount} overdue`)}"
             data-tooltip="${c(s)}"
             ${o.drillDownUrl?`data-href="${c(o.drillDownUrl)}"`:""}>
          <div class="hbar-head">
            <span>
              <strong>${c(o.coordinatorName)}</strong>
              <span class="subtle small"> · ${c(o.branchName)} · ${o.scheduledTasksCount} task(s)</span>
            </span>
            <span>
              <strong>${r}</strong>
              <span class="subtle small">(${o.approvedCount}/${o.assessmentCount})</span>
              ${o.overdueCount>0?`<span class="tag red" style="margin-left:4px;">${o.overdueCount} overdue</span>`:""}
            </span>
          </div>
          <div class="progress">
            <b style="width:${Math.min(100,Math.max(0,n))}%; background:${u};"></b>
          </div>
        </div>
      `}).join("");i.innerHTML=`<div class="hbar-list" role="list">${e}</div>`,D(i)}function F(i,t,e,o){if(!t||t.length===0||e===0){T(i,o);return}const n=t.filter(s=>s.count>0).map(s=>{const u=s.count/e*100,m=b(s.percentage,1),p=`<strong>${c(s.label)}</strong><br/>${s.count} of ${e} (${m})`;return`<div class="stack-bar-slice" style="width:${u.toFixed(2)}%; background:${c(s.color)};"
        tabindex="0" role="button" aria-label="${c(`${s.label}: ${s.count} of ${e} (${m})`)}"
        data-tooltip="${c(p)}"
        ${s.drillDownUrl?`data-href="${c(s.drillDownUrl)}"`:""}></div>`}).join(""),r=t.map(s=>{const u=b(s.percentage,1),m=`<strong>${c(s.label)}</strong><br/>${s.count} of ${e} (${u})`;return`
        <div class="chart-legend-row ${s.drillDownUrl?"is-clickable":""}"
             tabindex="0"
             role="${s.drillDownUrl?"link":"listitem"}"
             data-tooltip="${c(m)}"
             ${s.drillDownUrl?`data-href="${c(s.drillDownUrl)}"`:""}>
          <span class="chart-legend-label">
            <span class="chart-swatch" style="background:${c(s.color)};"></span>
            <span>${c(s.label)}</span>
          </span>
          <span class="chart-legend-val"><strong>${s.count}</strong> <span class="subtle small">(${u})</span></span>
        </div>
      `}).join("");i.innerHTML=`
    <div class="stack-bar-track" role="group" aria-label="Status breakdown">${n}</div>
    <div class="chart-legend-list" role="list" style="margin-top:12px;">${r}</div>
  `,D(i)}function J(i,t){if(!t||t.every(n=>n.totalCount===0)){T(i,"No corrective actions found for this period");return}const e=Math.max(1,...t.map(n=>n.totalCount)),o=t.map(n=>{const r=n.totalCount/e*100,s=`<strong>${c(n.priority)} Priority</strong><br/>Total: ${n.totalCount} · Open: ${n.openCount} · In Progress: ${n.inProgressCount} · Awaiting Verify: ${n.awaitingVerificationCount} · Returned: ${n.returnedForWorkCount} · Closed: ${n.closedCount} · Overdue: ${n.overdueCount}`,u=n.priority==="Critical"?"#bf4351":n.priority==="High"?"#b67812":n.priority==="Medium"?"#2863e6":"#6c7890";return`
        <div class="hbar-row is-clickable" tabindex="0" role="link" data-tooltip="${c(s)}" data-href="/corrective-actions?priority=${encodeURIComponent(n.priority)}">
          <div class="hbar-head">
            <span><strong>${c(n.priority)}</strong></span>
            <span>
              <strong>${n.totalCount}</strong>
              <span class="subtle small"> · ${n.closedCount} closed</span>
              ${n.overdueCount>0?`<span class="tag red" style="margin-left:4px;">${n.overdueCount} overdue</span>`:""}
            </span>
          </div>
          <div class="progress">
            <b style="width:${r.toFixed(1)}%; background:${u};"></b>
          </div>
        </div>
      `}).join("");i.innerHTML=`<div class="hbar-list" role="list">${o}</div>`,D(i)}function j(i,t,e="completion"){if(!t||!t.schools||t.schools.length===0){T(i,"No authorized school data for this period");return}const o=[...t.schools].sort((s,u)=>e==="score"?(u.averageApprovedScore??-1)-(s.averageApprovedScore??-1):e==="overdue"?u.overdueAssessmentsCount-s.overdueAssessmentsCount:(u.completionRate??-1)-(s.completionRate??-1)),n=Math.max(1,...o.map(s=>s.overdueAssessmentsCount)),r=o.map(s=>{const u=e==="score"?s.averageApprovedScore??0:e==="overdue"?s.overdueAssessmentsCount/n*100:s.completionRate??0,m=e==="score"?b(s.averageApprovedScore,2):e==="overdue"?`${s.overdueAssessmentsCount} overdue`:b(s.completionRate,1),p=e==="overdue"?s.overdueAssessmentsCount>0?"#bf4351":"#16866a":e==="score"?"#7556b7":"#2863e6",f=s.assessmentCount>0&&s.assessmentCount<5?' <span class="tag amber" title="Fewer than 5 assessments">Small sample</span>':"",l=`<strong>${c(s.schoolName)}</strong> (${s.branchCount} campus/es)<br/>Completion: ${b(s.completionRate,1)} (${s.approvedCount}/${s.assessmentCount})<br/>Avg Approved Score: ${b(s.averageApprovedScore,2)} (${s.scoredAssessmentsCount} scored)<br/>Overdue Assessments: ${s.overdueAssessmentsCount} · Open Actions: ${s.openCorrectiveActionsCount}`;return`
        <div class="hbar-row ${s.drillDownUrl?"is-clickable":""}"
             tabindex="0"
             role="${s.drillDownUrl?"link":"listitem"}"
             data-tooltip="${c(l)}"
             ${s.drillDownUrl?`data-href="${c(s.drillDownUrl)}"`:""}>
          <div class="hbar-head">
            <span><strong>${c(s.schoolName)}</strong>${f}</span>
            <span><strong>${m}</strong> <span class="subtle small">(${s.assessmentCount} assessments)</span></span>
          </div>
          <div class="progress">
            <b style="width:${Math.min(100,Math.max(0,u)).toFixed(1)}%; background:${p};"></b>
          </div>
        </div>
      `}).join("");i.innerHTML=`<div class="hbar-list" role="list">${r}</div>`,D(i)}class Q{constructor(t){S(this,"root");S(this,"abortCtrl",null);S(this,"requestSeq",0);S(this,"currentData",null);S(this,"schoolSortMetric","completion");this.root=t}init(){const t=document.getElementById("analytics-initial-data");if(t&&t.textContent)try{this.currentData=JSON.parse(t.textContent),this.renderCharts(this.currentData)}catch(e){console.warn("Failed to parse initial analytics payload",e)}this.bindControls()}bindControls(){const t=this.root.querySelector("#analytics-filter-form"),e=this.root.querySelector("#btn-refresh-analytics"),o=this.root.querySelector("#btn-clear-analytics"),n=this.root.querySelector("#ana-date-from"),r=this.root.querySelector("#ana-date-to"),s=this.root.querySelector("#ana-school"),u=this.root.querySelector("#ana-branch"),m=this.root.querySelector("#ana-grade"),p=this.root.querySelector("#ana-section");t&&t.addEventListener("submit",f=>{f.preventDefault(),this.fetchAndUpdate(!1)}),e&&e.addEventListener("click",()=>{this.fetchAndUpdate(!0)}),o&&o.addEventListener("click",()=>{if(t){t.querySelectorAll('input[type="date"]').forEach(l=>l.value=""),t.querySelectorAll("select").forEach(l=>{l.selectedIndex=0});const f=t.querySelector("#ana-granularity");f&&(f.value="month")}this.syncCascadingBranchOptions(),this.syncCascadingSectionOptions(),this.fetchAndUpdate(!1)}),this.root.querySelectorAll("[data-date-preset]").forEach(f=>{f.addEventListener("click",()=>{const l=f.getAttribute("data-date-preset"),h=f.getAttribute("data-local-today")||new Date().toISOString().slice(0,10);if(!(!n||!r)){if(l==="month")n.value=`${h.slice(0,7)}-01`,r.value=h;else if(l==="30d"){const a=new Date(h+"T00:00:00");a.setDate(a.getDate()-29),n.value=a.toISOString().slice(0,10),r.value=h}else l==="all"&&(n.value="",r.value="");this.fetchAndUpdate(!1)}})}),s&&u&&s.addEventListener("change",()=>this.syncCascadingBranchOptions()),m&&p&&m.addEventListener("change",()=>this.syncCascadingSectionOptions()),this.root.querySelectorAll("[data-school-sort]").forEach(f=>{f.addEventListener("click",()=>{const l=f.getAttribute("data-school-sort");if(l){this.schoolSortMetric=l,this.root.querySelectorAll("[data-school-sort]").forEach(a=>a.classList.remove("primary")),f.classList.add("primary");const h=this.root.querySelector("#chart-school-comparison");h&&this.currentData&&j(h,this.currentData.schoolComparison,this.schoolSortMetric)}})})}syncCascadingBranchOptions(){var n;const t=this.root.querySelector("#ana-school"),e=this.root.querySelector("#ana-branch");if(!t||!e)return;const o=t.value;Array.from(e.options).forEach(r=>{const s=r.getAttribute("data-parent-id");!r.value||!o||!s?r.hidden=!1:r.hidden=s!==o}),(n=e.selectedOptions[0])!=null&&n.hidden&&(e.value="")}syncCascadingSectionOptions(){var n;const t=this.root.querySelector("#ana-grade"),e=this.root.querySelector("#ana-section");if(!t||!e)return;const o=t.value;Array.from(e.options).forEach(r=>{const s=r.getAttribute("data-parent-id");!r.value||!o||!s?r.hidden=!1:r.hidden=s!==o}),(n=e.selectedOptions[0])!=null&&n.hidden&&(e.value="")}showError(t){const e=this.root.querySelector("#analytics-error-banner");e&&(t?(e.hidden=!1,e.innerHTML=`<b>Unable to update analytics:</b> ${c(t)}`):(e.hidden=!0,e.textContent=""))}buildQueryString(){const t=this.root.querySelector("#analytics-filter-form");if(!t)return{qs:"",validationError:null};const e=new FormData(t),o=(e.get("dateFrom")||"").trim(),n=(e.get("dateTo")||"").trim();if(o&&n&&o>n)return{qs:"",validationError:"From Date cannot be later than To Date."};const r=new URLSearchParams;return e.forEach((s,u)=>{const m=String(s).trim();m&&r.set(u,m)}),{qs:r.toString(),validationError:null}}async fetchAndUpdate(t){const{qs:e,validationError:o}=this.buildQueryString();if(o){this.showError(o);return}this.showError(null),this.abortCtrl&&this.abortCtrl.abort(),this.abortCtrl=new AbortController;const n=++this.requestSeq,r=this.root.querySelector("#btn-refresh-analytics"),s=this.root.querySelector("#btn-apply-analytics"),u=this.root.querySelector("#analytics-loading-indicator"),m=this.root.getAttribute("data-analytics-endpoint")||"/analytics/data";r&&(r.disabled=!0,r.textContent=t?"↻ Refreshing...":"↻ Refresh Data"),s&&(s.disabled=!0),u&&(u.hidden=!1);try{const p=e?`${m}?${e}`:m,f=await fetch(p,{method:"GET",headers:{Accept:"application/json","X-Requested-With":"XMLHttpRequest"},cache:"no-store",signal:this.abortCtrl.signal}),l=await f.json();if(n!==this.requestSeq)return;if(!f.ok||!l.success||!l.data){this.showError((l==null?void 0:l.message)||`Failed to load analytics (status ${f.status}).`);return}this.currentData=l.data,this.updateDom(this.currentData);const h=window.location.pathname,a=e?`${h}?${e}`:h;window.location.pathname+window.location.search!==a&&window.history.replaceState(null,"",a)}catch(p){if((p==null?void 0:p.name)==="AbortError"||n!==this.requestSeq)return;this.showError((p==null?void 0:p.message)||"Network error while refreshing analytics.")}finally{n===this.requestSeq&&(r&&(r.disabled=!1,r.textContent="↻ Refresh Data"),s&&(s.disabled=!1),u&&(u.hidden=!0))}}updateDom(t){const e=this.root.querySelector("#analytics-scope-summary"),o=this.root.querySelector("#analytics-period-summary"),n=this.root.querySelector("#analytics-session-summary"),r=this.root.querySelector("#analytics-last-updated");e&&(e.textContent=t.context.scopeSummary),o&&(o.textContent=t.context.periodSummary),n&&(n.textContent=t.context.sessionSummary),r&&(r.textContent=t.context.lastUpdatedDisplay);const s=this.root.querySelector("#analytics-kpi-grid");s&&(s.innerHTML=t.kpis.map(a=>{const g=a.tone==="green"?"var(--green)":a.tone==="blue"?"var(--blue)":a.tone==="amber"?"var(--amber)":a.tone==="red"?"var(--red)":a.tone==="purple"?"var(--purple)":"var(--ink)",d=a.drillDownUrl?`<a href="${c(a.drillDownUrl)}" class="card metric clickable">`:'<div class="card metric">',C=a.drillDownUrl?"</a>":"</div>";return`${d}
          <div class="k">${c(a.title)}</div>
          <div class="v" style="color:${g};">${c(a.valueDisplay)}</div>
          <div class="sub">${c(a.subtext)}</div>
        ${C}`}).join(""));const u=this.root.querySelector("#analytics-needs-attention");u&&(!t.needsAttention||t.needsAttention.length===0?u.innerHTML=`
          <div class="empty-state" style="padding:20px; text-align:center; color:var(--muted);">
            <strong>Nothing urgent right now</strong>
            <div class="subtle small" style="margin-top:4px;">All items in the selected period are on track.</div>
          </div>`:u.innerHTML=t.needsAttention.map(a=>`
            <div class="attention-row">
              <div class="attention-main">
                <div class="attention-cat">
                  <span class="tag ${a.tone==="red"?"red":a.tone==="blue"?"blue":a.tone==="purple"?"purple":"amber"}">${c(a.category)}</span>
                  ${a.dueLabel?`<span class="subtle small">${c(a.dueLabel)}</span>`:""}
                </div>
                <strong>${c(a.title)}</strong>
                <div class="subtle small">${c(a.detail)}</div>
              </div>
              <a href="${c(a.drillDownUrl)}" class="btn sm">${c(a.actionLabel)}</a>
            </div>
          `).join(""));const m=this.root.querySelector("#analytics-obs-summary");if(m&&t.teacherObservations){const a=t.teacherObservations;m.innerHTML=a.isTeacherSelfView?`<span>Released: <strong>${a.releasedCount}</strong></span> · <span>Acknowledged: <strong>${a.acknowledgedCount}</strong></span> · <span>Awaiting Ack: <strong>${a.releasedNotAcknowledgedCount}</strong></span> · <span>Avg Score: <strong>${b(a.averageApprovedScore,2)}</strong></span>`:`<span>Total: <strong>${a.totalObservationsCount}</strong></span> · <span>Approved: <strong>${a.approvedCount}</strong></span> · <span>Awaiting Release: <strong>${a.awaitingReleaseCount}</strong></span> · <span>Acknowledged: <strong>${a.acknowledgedCount}</strong></span> · <span>Avg Score: <strong>${b(a.averageApprovedScore,2)}</strong></span>`}const p=this.root.querySelector("#analytics-ca-summary");if(p&&t.correctiveActions){const a=t.correctiveActions;p.innerHTML=`<span>Total: <strong>${a.totalActionsCount}</strong></span> · <span>Open: <strong>${a.openCount}</strong></span> · <span>In Progress: <strong>${a.inProgressCount}</strong></span> · <span>Awaiting Verify: <strong>${a.awaitingVerificationCount}</strong></span> · <span>Returned: <strong>${a.returnedForWorkCount}</strong></span> · <span>Overdue: <strong style="color:${a.overdueOpenCount>0?"var(--red)":"inherit"};">${a.overdueOpenCount}</strong></span> · <span>Closure: <strong>${b(a.closureRate,1)}</strong> (${a.closedCount}/${a.eligibleForClosureCount})</span>`}const f=this.root.querySelector("#analytics-student-summary");if(f&&t.studentProgress){const a=t.studentProgress,g=(a.gradeSectionSummaries||[]).map(d=>`
        <tr>
          <td><strong>${c(d.gradeName)}</strong>${d.sectionName&&d.sectionName!=="-"?` · ${c(d.sectionName)}`:""}</td>
          <td>${d.scheduledTasksCount}</td>
          <td>${d.distinctStudentsAssessed}</td>
          <td><strong>${d.assessmentCount}</strong></td>
          <td><span class="tag green">${d.approvedCount}</span></td>
          <td>${d.overdueCount>0?`<span class="tag red">${d.overdueCount}</span>`:"0"}</td>
          <td>${b(d.completionRate,1)}</td>
          <td>${b(d.averageApprovedScore,2)}</td>
        </tr>
      `).join("");f.innerHTML=`
        <div class="analytics-mini-stats">
          <span>Tasks: <strong>${a.scheduledTasksCount}</strong></span>
          <span>Distinct Students: <strong>${a.distinctStudentsAssessed}</strong></span>
          <span>Individual Assessments: <strong>${a.assessmentCount}</strong></span>
          <span>Completion: <strong>${b(a.completionRate,1)}</strong> (${a.approvedCount}/${a.assessmentCount})</span>
          <span>Avg Score: <strong>${b(a.averageApprovedScore,2)}</strong></span>
        </div>
        ${g?`
          <div class="table-wrap" style="margin-top:10px;">
            <table class="tbl">
              <thead>
                <tr><th>Grade / Section</th><th>Tasks</th><th>Students</th><th>Assessments</th><th>Approved</th><th>Overdue</th><th>Completion</th><th>Avg Score</th></tr>
              </thead>
              <tbody>${g}</tbody>
            </table>
          </div>`:'<div class="chart-empty-state" style="padding:20px;"><div class="chart-empty-title">No student assessments for this period</div></div>'}
      `}const l=this.root.querySelector("#analytics-teacher-forms-summary");if(l&&t.teacherFormsProgress){const a=t.teacherFormsProgress,g=(a.recentItems||[]).map(d=>`
        <div class="attention-row">
          <div class="attention-main">
            <div class="attention-cat">
              <span class="tag ${d.status==="Draft"?d.isOverdue?"red":"amber":d.status==="Reviewed"?"green":"blue"}">${c(d.status)}</span>
              <span class="subtle small">${c(d.gradeSubjectLabel)}</span>
            </div>
            <strong>${c(d.title)}</strong>
            <div class="subtle small">${c(d.teacherName)}${d.dueDate?` · Due ${new Date(d.dueDate).toLocaleDateString()}`:""}</div>
          </div>
          <a href="${c(d.drillDownUrl)}" class="btn sm">${d.status==="Draft"?"Open →":"View →"}</a>
        </div>
      `).join("");l.innerHTML=`
        <div class="analytics-mini-stats">
          <span>Total Forms: <strong>${a.totalFormsCount}</strong></span>
          <span>Draft: <strong>${a.draftCount}</strong></span>
          <span>Submitted: <strong>${a.submittedCount}</strong></span>
          <span>Reviewed: <strong>${a.reviewedCount}</strong></span>
          <span>Overdue Drafts: <strong style="color:${a.overdueDraftCount>0?"var(--red)":"inherit"};">${a.overdueDraftCount}</strong></span>
          <span>Submission Rate: <strong>${b(a.submissionRate,1)}</strong> (${a.submittedCount+a.reviewedCount}/${a.totalFormsCount})</span>
        </div>
        <div class="subtle small" style="margin-top:8px;">${c(a.limitationNote)}</div>
        ${g?`<div style="margin-top:10px; display:flex; flex-direction:column; gap:8px;">${g}</div>`:""}
      `}const h=this.root.querySelector("#analytics-school-comparison-table");if(h&&t.schoolComparison){const a=t.schoolComparison;if(!a.schools||a.schools.length===0)h.innerHTML='<div class="subtle small">No authorized schools matched these filters.</div>';else{const g=a.schools.map(d=>`
          <tr>
            <td><strong>${c(d.schoolName)}</strong><div class="subtle small">${c(d.schoolCode)} · ${d.branchCount} campus(es)</div></td>
            <td><strong>${d.assessmentCount}</strong><div class="subtle small">${d.scheduledTasksCount} task(s)</div></td>
            <td><span class="tag green">${d.approvedCount}</span></td>
            <td>${b(d.completionRate,1)}</td>
            <td>${b(d.averageApprovedScore,2)}<div class="subtle small">${d.scoredAssessmentsCount} scored</div></td>
            <td>${d.overdueAssessmentsCount>0?`<span class="tag red">${d.overdueAssessmentsCount}</span>`:"0"}</td>
            <td>${d.openCorrectiveActionsCount}${d.overdueCorrectiveActionsCount>0?` <span class="tag red">${d.overdueCorrectiveActionsCount} overdue</span>`:""}</td>
            <td>${d.drillDownUrl?`<a href="${c(d.drillDownUrl)}" class="btn sm">Drill Down →</a>`:""}</td>
          </tr>
        `).join("");h.innerHTML=`
          <div class="table-wrap">
            <table class="tbl">
              <thead>
                <tr><th>School</th><th>Assessments</th><th>Approved</th><th>Completion</th><th>Avg Score</th><th>Overdue</th><th>Open Actions</th><th></th></tr>
              </thead>
              <tbody>${g}</tbody>
            </table>
          </div>
        `}}this.renderCharts(t)}renderCharts(t){const e=this.root.querySelector("#chart-status-distribution");e&&z(e,t.assessmentStatusDistribution);const o=this.root.querySelector("#chart-completion-trend");o&&G(o,t.completionTrend);const n=this.root.querySelector("#chart-coordinator-workload");n&&X(n,t.coordinatorComparison);const r=this.root.querySelector("#chart-observation-status");r&&t.teacherObservations&&F(r,t.teacherObservations.statusSegments,t.teacherObservations.isTeacherSelfView?t.teacherObservations.releasedCount:t.teacherObservations.totalObservationsCount,"No teacher observations found for this period");const s=this.root.querySelector("#chart-corrective-status");s&&t.correctiveActions&&F(s,t.correctiveActions.statusSegments,t.correctiveActions.totalActionsCount,"No corrective actions found for this period");const u=this.root.querySelector("#chart-corrective-priority");u&&t.correctiveActions&&J(u,t.correctiveActions.priorityBreakdown);const m=this.root.querySelector("#chart-school-comparison");m&&t.schoolComparison&&j(m,t.schoolComparison,this.schoolSortMetric)}}function Y(){document.querySelectorAll("[data-dashboard-analytics-root]").forEach(t=>{new Q(t).init()})}function W(){const i=document.querySelector('meta[name="csrf-token"]');return(i==null?void 0:i.getAttribute("content"))||""}function k(i){const t=document.createElement("div");return t.textContent=i,t.innerHTML}function Z(){const i=document.getElementById("btn-notif-bell"),t=document.getElementById("notif-dropdown"),e=document.getElementById("unread-notifications-count"),o=document.getElementById("notif-dropdown-list"),n=document.getElementById("btn-notif-mark-all");if(!i||!t||!e||!o)return;let r=!1,s=null;const u=l=>{const h=Math.max(0,Number(l)||0);e.textContent=h>99?"99+":String(h),e.hidden=h===0,i.setAttribute("aria-label",h>0?`Notifications (${h} unread)`:"Notifications"),n&&(n.hidden=h===0)},m=l=>{if(u(l.unreadCount),!l.recent||l.recent.length===0){o.innerHTML=`
        <div class="notif-empty">
          <div class="notif-empty-title">You're all caught up</div>
          <div class="notif-empty-sub">New task, review, and observation alerts will appear here.</div>
        </div>
      `;return}o.innerHTML=l.recent.map(h=>{const a=h.isRead?"read":"unread",g=h.isRead?"":`<button type="button" class="notif-item-read-btn" data-notif-read="${k(h.id)}" aria-label="Mark as read">Mark as read</button>`,d=h.isRead?"":'<span class="notif-dot" aria-hidden="true"></span>';return`
          <div class="notif-item ${a}" data-notif-id="${k(h.id)}">
            <div class="notif-item-top">
              <span class="notif-item-cat">${k(h.icon)} ${k(h.categoryLabel)}</span>
              <span class="notif-item-time">${k(h.createdAtLocalDisplay||h.relativeTimeDisplay)}</span>
            </div>
            <a href="${k(h.openUrl)}" class="notif-item-link">
              <div class="notif-item-title">${d}${k(h.title)}</div>
              <div class="notif-item-msg">${k(h.message)}</div>
            </a>
            ${g?`<div class="notif-item-actions">${g}</div>`:""}
          </div>
        `}).join("")},p=async()=>{try{const l=await fetch("/notifications/summary?take=8",{headers:{Accept:"application/json"},credentials:"same-origin"});if(!l.ok)return;const h=await l.json();s=h,m(h)}catch{}},f=l=>{r=l,t.hidden=!l,i.setAttribute("aria-expanded",l?"true":"false"),l&&p()};i.addEventListener("click",l=>{l.stopPropagation(),f(!r)}),t.addEventListener("click",l=>{l.stopPropagation()}),document.addEventListener("click",()=>{r&&f(!1)}),document.addEventListener("keydown",l=>{l.key==="Escape"&&r&&(f(!1),i.focus())}),o.addEventListener("click",async l=>{const h=l.target,a=h==null?void 0:h.closest("[data-notif-read]");if(!a)return;l.preventDefault(),l.stopPropagation();const g=a.getAttribute("data-notif-read");if(g){a.disabled=!0;try{const d=await fetch(`/notifications/${encodeURIComponent(g)}/read`,{method:"POST",headers:{Accept:"application/json","X-Requested-With":"XMLHttpRequest",RequestVerificationToken:W()},credentials:"same-origin"});if(d.ok){const C=await d.json();if(s&&(C!=null&&C.data)){s.unreadCount=C.data.unreadCount;const L=s.recent.find(A=>A.id===g);L&&(L.isRead=!0),m(s)}else await p()}}finally{a.disabled=!1}}}),n&&n.addEventListener("click",async l=>{l.preventDefault(),n.disabled=!0;try{(await fetch("/notifications/read-all",{method:"POST",headers:{Accept:"application/json","X-Requested-With":"XMLHttpRequest",RequestVerificationToken:W()},credentials:"same-origin"})).ok&&s&&(s.unreadCount=0,s.recent.forEach(a=>a.isRead=!0),m(s))}finally{n.disabled=!1}}),p()}const B={overview:"/dashboard",dashboard:"/dashboard",platform:"/platform","org-dashboard":"/organization/dashboard",tasks:"/tasks",calendar:"/calendar",assessments:"/assessments",teacherForms:"/teacher-forms",observations:"/observations",academic:"/academic",students:"/students",directory:"/staff",staff:"/staff",templates:"/templates",assignments:"/assignments",reviews:"/reviews",actions:"/corrective-actions","corrective-actions":"/corrective-actions",reports:"/reports",insights:"/analytics",analytics:"/analytics",notifications:"/notifications",settings:"/settings",audit:"/audit",tenants:"/platform/organizations",packages:"/platform/packages",subscriptions:"/platform/subscriptions"};class V{constructor(){S(this,"currentRole","Principal");S(this,"currentPage","overview");S(this,"isPhoneMode",!1);S(this,"isInitialized",!1)}init(){if(this.isInitialized)return;this.isInitialized=!0,console.log("✦ EduScope Academic Monitoring Client Initialized");const t=window.EDUSCOPE_ACTIVE_MODULE;if(t&&typeof t=="string")this.currentPage=t;else{const o=window.location.pathname.toLowerCase();for(const[n,r]of Object.entries(B))if(o===r||r!=="/dashboard"&&o.startsWith(r+"/")){this.currentPage=n;break}}const e=window.EDUSCOPE_USER_ROLE;e&&typeof e=="string"&&(this.currentRole=e),this.bindEvents(),this.updateActiveNavState(),this.checkSession(),Y(),Z()}bindEvents(){const t=document.getElementById("btn-phone-toggle");t&&t.addEventListener("click",()=>{this.isPhoneMode=!this.isPhoneMode,document.body.classList.toggle("phone-mode",this.isPhoneMode),t.textContent=this.isPhoneMode?"▣ Desktop":"▯ Phone Preview",x(this.isPhoneMode?"Phone preview mode activated":"Desktop view restored")});const e=document.getElementById("btn-menu-toggle"),o=document.querySelector(".sidebar"),n=document.getElementById("sidebar-overlay");e&&o&&e.addEventListener("click",()=>{const r=o.classList.toggle("open");n&&n.classList.toggle("active",r)}),n&&o&&n.addEventListener("click",()=>{o.classList.remove("open"),n.classList.remove("active")}),document.addEventListener("click",r=>{const s=r.target.closest("[data-page]");if(s){o&&o.classList.remove("open"),n&&n.classList.remove("active");const u=r.target.closest("a"),m=u==null?void 0:u.getAttribute("href");if(m&&m!=="#"&&!m.startsWith("javascript:"))return;const p=s.getAttribute("data-page");p&&(r.preventDefault(),this.navigateTo(p))}}),document.addEventListener("click",r=>{const s=r.target.closest(".academic-tab-btn");if(s){const u=s.getAttribute("data-academic-tab");u&&(r.preventDefault(),this.switchAcademicTab(u))}})}navigateTo(t){const e=B[t]||`/${t}`,o=window.location.pathname.toLowerCase();if(!(o===e||o==="/"&&e==="/dashboard")){window.location.href=e;return}this.currentPage=t,this.updateActiveNavState();const r=document.querySelectorAll(".module-view");if(r.length>1){r.forEach(m=>{m.classList.add("hidden")});const u=document.getElementById(`view-${t}`);u?u.classList.remove("hidden"):console.warn(`View #view-${t} not found in DOM`)}const s=document.querySelector(".main");s&&(s.scrollTop=0),window.scrollTo({top:0,behavior:"smooth"})}switchAcademicTab(t){document.querySelectorAll(".academic-tab-btn").forEach(o=>{o.getAttribute("data-academic-tab")===t?o.classList.add("active"):o.classList.remove("active")}),document.querySelectorAll(".academic-tab-content").forEach(o=>{o.classList.add("hidden")});const e=document.getElementById(`academic-tab-${t}`);e&&e.classList.remove("hidden")}updateActiveNavState(){document.querySelectorAll(".nav-btn").forEach(t=>{t.getAttribute("data-page")===this.currentPage?t.classList.add("active"):t.classList.remove("active")}),document.querySelectorAll(".bottom-nav button, .bottom-nav a").forEach(t=>{t.getAttribute("data-page")===this.currentPage?t.classList.add("active"):t.classList.remove("active")})}filterNavigationByRole(){this.updateActiveNavState()}showToast(t,e){x(t,e)}openModal(t,e,o){U(t,e,o)}closeModal(){M()}async checkSession(){var n;const t=document.getElementById("api-status-dot"),e=document.getElementById("api-status-text");try{const r=performance.now(),s=await $.get("/api/v1/health"),u=Math.round(performance.now()-r);s.success&&((n=s.data)==null?void 0:n.status)==="Healthy"?(console.log(`✓ API health verified in ${u}ms:`,s.data),t&&(t.style.background="#16866a"),e&&(e.textContent=`API Online (${u}ms)`)):(t&&(t.style.background="#bf4351"),e&&(e.textContent="API Degraded"))}catch(r){console.warn("API health check error:",r),t&&(t.style.background="#bf4351"),e&&(e.textContent="API Offline")}const o=document.getElementById("btn-api-status");o&&!o.hasAttribute("data-bound")&&(o.setAttribute("data-bound","true"),o.addEventListener("click",()=>this.runApiSmokeTest()))}async runApiSmokeTest(){var s,u,m,p,f;const t=$.getBaseUrl()||window.location.origin;U("Live API & Backend Connectivity Smoke Test",`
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
      `,'<button class="btn sm" id="btn-rerun-smoke">Re-run Tests</button><button class="btn sm primary" onclick="EduScope.closeModal()">Close</button>'),(s=document.getElementById("btn-rerun-smoke"))==null||s.addEventListener("click",()=>this.runApiSmokeTest());const e=document.getElementById("smoke-step-health"),o=document.getElementById("smoke-step-login"),n=document.getElementById("smoke-step-me"),r=document.getElementById("smoke-summary");try{const l=performance.now(),h=await $.get("/api/v1/health"),a=Math.round(performance.now()-l);if(h.success)e&&(e.style.background="#eaf7f2",e.style.borderColor="#b7e4d2",e.innerHTML=`✅ <b>Step 1: Health Check Passed (${a}ms)</b><br><small style="color:#16866a">Status: ${(u=h.data)==null?void 0:u.status} | Version: ${(m=h.data)==null?void 0:m.version} | Environment: ${(p=h.data)==null?void 0:p.environment}</small>`);else{e&&(e.style.background="#fef0f1",e.innerHTML=`❌ <b>Step 1: Health Check Failed</b><br><small style="color:#bf4351">${h.message}</small>`);return}const g=performance.now(),d=await $.post("/api/v1/auth/login",{email:"nadia@greenfield.edu.pk",password:"Password123!"}),C=Math.round(performance.now()-g);if(d.success&&((f=d.data)!=null&&f.token))$.setToken(d.data.token),o&&(o.style.background="#eaf7f2",o.style.borderColor="#b7e4d2",o.innerHTML=`✅ <b>Step 2: Database Authentication Passed (${C}ms)</b><br><small style="color:#16866a">Authenticated User: ${d.data.user.fullName} (${d.data.user.email}) | Role: ${d.data.user.role} | Tenant: ${d.data.user.tenantName}</small>`);else{o&&(o.style.background="#fef0f1",o.innerHTML=`❌ <b>Step 2: Login Failed</b><br><small style="color:#bf4351">${d.message}</small>`);return}const L=performance.now(),A=await $.get("/api/v1/auth/me"),O=Math.round(performance.now()-L);A.success&&A.data?(n&&(n.style.background="#eaf7f2",n.style.borderColor="#b7e4d2",n.innerHTML=`✅ <b>Step 3: Protected Claims Verification Passed (${O}ms)</b><br><small style="color:#16866a">JWT Token Validated by Server | Subject: ${A.data.fullName} | User ID: ${A.data.id}</small>`),r&&(r.innerHTML=`
            <div style="padding: 12px; background: #eaf7f2; border: 1px solid #16866a; border-radius: 10px; color: #16866a; font-weight: bold; text-align: center;">
              🎉 Live API-to-Web Communication Verified End-to-End!<br>
              <span style="font-size: 11px; font-weight: normal;">Browser Fetch ↔ Web API (HTTPS) ↔ ASP.NET Identity ↔ SQL Server ↔ JWT Authorizer</span>
            </div>
          `)):n&&(n.style.background="#fef0f1",n.innerHTML=`❌ <b>Step 3: Protected Authorization Check Failed</b><br><small style="color:#bf4351">${A.message}</small>`)}catch(l){r&&(r.innerHTML=`<div class="tag red">Smoke test failed with unexpected exception: ${l.message}</div>`)}}}const P=new V;return window.EduScope=P,typeof document<"u"&&(document.readyState==="loading"?document.addEventListener("DOMContentLoaded",()=>{P.init()}):P.init()),w.EduScopeApp=V,w.PAGE_ROUTES=B,w.default=P,Object.defineProperties(w,{__esModule:{value:!0},[Symbol.toStringTag]:{value:"Module"}}),w})({});
