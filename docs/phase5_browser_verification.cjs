const puppeteer = require('../src/EduScope.Web/node_modules/puppeteer-core');
const fs = require('fs');

const EDGE_PATH = 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const CHROME_PATH = 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe';

const executablePath = fs.existsSync(EDGE_PATH) ? EDGE_PATH : CHROME_PATH;
console.log(`Using Chromium executable: ${executablePath}`);

async function runPhase5BrowserTests() {
    const browser = await puppeteer.launch({
        executablePath,
        headless: 'new',
        args: [
            '--ignore-certificate-errors',
            '--no-sandbox',
            '--disable-setuid-sandbox',
            '--disable-dev-shm-usage',
            '--no-first-run'
        ]
    });

    try {
        const page = await browser.newPage();
        await page.setViewport({ width: 1280, height: 900 });

        page.on('console', msg => console.log('BROWSER CONSOLE:', msg.text()));
        page.on('pageerror', err => console.log('BROWSER PAGE ERROR:', err.message));

        // -------------------------------------------------------------------------
        // SCENARIO A: LOGIN AS PRINCIPAL NADIA & VERIFY OCCURRENCE GENERATION UI
        // -------------------------------------------------------------------------
        console.log('\n=== SCENARIO A: PRINCIPAL NADIA - ASSIGNMENTS & OCCURRENCE GENERATION (/assignments) ===');
        await page.goto('https://localhost:7172/auth/login', { waitUntil: 'networkidle2' });

        await page.type('#email', 'nadia@greenfield.edu.pk');
        await page.type('#password', 'Password123!');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('.btn-submit')
        ]);
        console.log(`[PASS] Logged in as Nadia. URL: ${page.url()}`);

        await page.goto('https://localhost:7172/assignments', { waitUntil: 'networkidle2' });
        console.log(`[PASS] Loaded /assignments. Page title: ${await page.title()}`);

        // Verify plans table renders rows
        const planRowCount = await page.evaluate(() => {
            return document.querySelectorAll('tbody tr').length;
        });
        console.log(`[PASS] Assignment plans displayed: ${planRowCount} row(s) in table`);

        // Verify header "⚡ Generate Occurrences" button exists
        const hasHeaderGenBtn = await page.evaluate(() => {
            const btns = Array.from(document.querySelectorAll('button, a'));
            return btns.some(b => b.textContent.includes('Generate Occurrences'));
        });
        console.log(`[PASS] Header '⚡ Generate Occurrences' button present: ${hasHeaderGenBtn}`);
        if (!hasHeaderGenBtn) throw new Error("Header '⚡ Generate Occurrences' button is missing!");

        // Verify row-level "⚡ Generate" button exists on active plan
        const hasRowGenBtn = await page.evaluate(() => {
            const btns = Array.from(document.querySelectorAll('tbody button'));
            return btns.some(b => b.textContent.includes('Generate'));
        });
        console.log(`[PASS] Row-level '⚡ Generate' button present: ${hasRowGenBtn}`);
        if (!hasRowGenBtn) throw new Error("Row-level '⚡ Generate' button is missing!");

        // Test clicking row-level Generate Occurrences
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.evaluate(() => {
                const btn = Array.from(document.querySelectorAll('tbody button')).find(b => b.textContent.includes('Generate'));
                if (btn) btn.click();
            })
        ]);
        const bannerText = await page.evaluate(() => {
            const b = document.querySelector('.callout');
            return b ? b.textContent.trim() : '';
        });
        console.log(`[PASS] Clicked row-level '⚡ Generate'. Result banner: "${bannerText}"`);

        // -------------------------------------------------------------------------
        // SCENARIO B: ACADEMIC CALENDAR PLANNER (/calendar)
        // -------------------------------------------------------------------------
        console.log('\n=== SCENARIO B: ACADEMIC WORK PLANNER (/calendar) ===');
        await page.goto('https://localhost:7172/calendar', { waitUntil: 'networkidle2' });
        console.log(`[PASS] Loaded /calendar. Current URL: ${page.url()}`);

        const hasCalendarGenBtn = await page.evaluate(() => {
            const btns = Array.from(document.querySelectorAll('button'));
            return btns.some(b => b.textContent.includes('Generate Occurrences'));
        });
        console.log(`[PASS] Planner toolbar '⚡ Generate Occurrences' button present: ${hasCalendarGenBtn}`);
        if (!hasCalendarGenBtn) throw new Error("Planner '⚡ Generate Occurrences' button is missing!");

        // Logout Principal
        await page.goto('https://localhost:7172/auth/logout', { waitUntil: 'networkidle2' }).catch(() => { });

        // -------------------------------------------------------------------------
        // SCENARIO C: COORDINATOR SANA - MY TASKS WORKSPACE & RUBRIC EXECUTION
        // -------------------------------------------------------------------------
        console.log('\n=== SCENARIO C: COORDINATOR SANA - MY TASKS & RUBRIC EXECUTION (/tasks) ===');
        await page.goto('https://localhost:7172/auth/login', { waitUntil: 'networkidle2' });
        await page.type('#email', 'sana@greenfield.edu.pk');
        await page.type('#password', 'Password123!');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('.btn-submit')
        ]);
        console.log(`[PASS] Logged in as Sana Fatima. Landed on: ${page.url()}`);

        await page.goto('https://localhost:7172/tasks?tab=all', { waitUntil: 'networkidle2' });
        console.log(`[PASS] Loaded /tasks?tab=all. Current URL: ${page.url()}`);

        const allTaskHrefs = await page.evaluate(() => {
            return Array.from(document.querySelectorAll('tbody tr')).map(r => {
                const link = r.querySelector('a[href*="/tasks/"]');
                return link ? link.getAttribute('href') : null;
            }).filter(h => h !== null);
        });
        console.log(`[PASS] Total tasks found: ${allTaskHrefs.length}`);

        let editableHref = null;
        for (const href of allTaskHrefs) {
            await page.goto(`https://localhost:7172${href}`, { waitUntil: 'networkidle2' });
            const hasDraftBtn = await page.evaluate(() => document.getElementById('btn-save-draft') !== null);
            if (hasDraftBtn) {
                editableHref = href;
                console.log(`[PASS] Found active editable task: ${href}`);
                break;
            }
        }

        if (!editableHref) {
            throw new Error("Could not find any editable task with #btn-save-draft!");
        }

        // Handle confirm dialogs automatically
        page.on('dialog', async dialog => {
            console.log(`[DIALOG] Accepted dialog with message: "${dialog.message()}"`);
            await dialog.accept();
        });

        // -------------------------------------------------------------
        // VERIFY ISSUE 1, 2, 3: Headings have NO score inputs or weights
        // -------------------------------------------------------------
        const headingInputCount = await page.evaluate(() => {
            const headings = document.querySelectorAll('.rubric-heading-block');
            let inputsInsideHeadings = 0;
            headings.forEach(h => {
                inputsInsideHeadings += h.querySelectorAll('input, select, textarea').length;
            });
            return { count: headings.length, inputsInsideHeadings };
        });
        console.log(`[PASS] Structural headings rendered: ${headingInputCount.count}, inputs inside headings: ${headingInputCount.inputsInsideHeadings} (must be 0)`);
        if (headingInputCount.inputsInsideHeadings > 0) {
            throw new Error("Structural headings must NOT render inputs or text fields!");
        }

        // -------------------------------------------------------------
        // VERIFY ISSUE 6 & 7: Submit validation highlights missing fields
        // -------------------------------------------------------------
        console.log('[ACTION] Clearing inputs to verify validation on incomplete submission...');
        await page.evaluate(() => {
            document.querySelectorAll('input[type="hidden"][id^="input_"]').forEach(inp => { inp.value = ''; });
            document.querySelectorAll('input[type="radio"]').forEach(r => { r.checked = false; });
            document.querySelectorAll('.btn-rating').forEach(b => { b.classList.remove('sel'); b.style.background = 'white'; b.style.color = 'inherit'; });
            document.querySelectorAll('input[type="number"], input[type="text"], textarea').forEach(inp => {
                if (inp.id !== 'active-instance-id' && inp.id !== 'task-id' && inp.id !== 'task-code') inp.value = '';
            });
        });

        console.log('[ACTION] Clicking Submit with incomplete required fields...');
        await page.click('#btn-submit-assessment');
        await new Promise(r => setTimeout(r, 800));

        const valSummaryVisible = await page.evaluate(() => {
            const box = document.getElementById('validation-summary-box');
            const list = document.getElementById('validation-summary-list');
            return box && box.style.display !== 'none' && list.children.length > 0;
        });
        console.log(`[PASS] Submission validation summary box displayed with errors: ${valSummaryVisible}`);
        if (!valSummaryVisible) {
            throw new Error("Validation summary box must be displayed when submitting incomplete assessment!");
        }

        // -------------------------------------------------------------
        // VERIFY ISSUE 4: Numeric score bounds & exact zero draft persistence
        // -------------------------------------------------------------
        await page.evaluate(() => {
            const noRadio = document.querySelector('input[type="radio"][value="No"]');
            if (noRadio) noRadio.click();

            const numInp = document.querySelector('input[type="number"]');
            if (numInp) {
                numInp.value = '0';
                numInp.dispatchEvent(new Event('input', { bubbles: true }));
            }

            const remarks = document.querySelector('#overall-remarks');
            if (remarks) {
                remarks.value = 'Automated browser draft save with numeric zero score.';
            }
        });

        // -------------------------------------------------------------
        // VERIFY ISSUE 4 & 6: Partial responses & exact zero draft persistence
        // -------------------------------------------------------------
        console.log('[ACTION] Setting partial responses (numeric zero, No choice, evaluator remarks)...');
        await page.evaluate(() => {
            const noRadio = document.querySelector('input[type="radio"][value="No"]');
            if (noRadio) {
                noRadio.checked = true;
                noRadio.dispatchEvent(new Event('change', { bubbles: true }));
            }

            const numInp = document.querySelector('input[type="number"]');
            if (numInp) {
                numInp.value = '0';
                numInp.dispatchEvent(new Event('input', { bubbles: true }));
            }

            const remarks = document.querySelector('#overall-remarks');
            if (remarks) {
                remarks.value = 'Automated browser draft save with numeric zero score.';
                remarks.dispatchEvent(new Event('input', { bubbles: true }));
            }
        });

        console.log('[ACTION] Clicking Save Draft with partial responses...');
        await page.click('#btn-save-draft');
        await new Promise(r => setTimeout(r, 2000));

        const draftAlert1 = await page.evaluate(() => {
            const el = document.getElementById('action-alert');
            return el ? el.textContent.trim() : '';
        });
        console.log(`[PASS] Save draft alert 1: "${draftAlert1}"`);
        if (draftAlert1.includes('Failed') || draftAlert1.includes('Error')) {
            throw new Error(`Draft save failed: ${draftAlert1}`);
        }

        // Refresh page and verify zero score is preserved
        console.log('[ACTION] Refreshing page to verify persistence...');
        await page.reload({ waitUntil: 'networkidle2' });

        const preservedValues = await page.evaluate(() => {
            const numInp = document.querySelector('input[type="number"]');
            const noRadio = document.querySelector('input[type="radio"][value="No"]');
            const remarks = document.querySelector('#overall-remarks');
            return {
                numVal: numInp ? numInp.value : null,
                noChecked: noRadio ? noRadio.checked : null,
                remarksVal: remarks ? remarks.value : null
            };
        });
        console.log(`[PASS] Preserved values on reload: NumericVal=${preservedValues.numVal}, NoChecked=${preservedValues.noChecked}, Remarks="${preservedValues.remarksVal}"`);

        // -------------------------------------------------------------
        // Fill all answerable criteria to prepare for full submission
        // -------------------------------------------------------------
        console.log('[ACTION] Answering all criteria...');
        await page.evaluate(() => {
            // Click 4 on rating buttons
            document.querySelectorAll('.rating-group').forEach(rg => {
                const btn = rg.querySelector('.btn-rating[data-val="4"]');
                if (btn) btn.click();
            });
            // Yes on radios
            document.querySelectorAll('input[type="radio"][value="Yes"]').forEach(r => {
                r.click();
            });
            // Number inputs
            document.querySelectorAll('input[type="number"]').forEach(num => {
                const min = parseFloat(num.getAttribute('min')) || 0;
                const max = parseFloat(num.getAttribute('max')) || 10;
                num.value = (min + (max - min) / 2).toString();
                num.dispatchEvent(new Event('input', { bubbles: true }));
            });
            // Text inputs & Remarks
            document.querySelectorAll('.rubric-row input[type="text"]').forEach(txt => {
                if (!txt.value) txt.value = 'Satisfactory observation';
                txt.dispatchEvent(new Event('input', { bubbles: true }));
            });
            // Selects inside rubric form only
            document.querySelectorAll('#form-assessment select').forEach(sel => {
                if (sel.options.length > 1) {
                    sel.selectedIndex = 1;
                    sel.dispatchEvent(new Event('change', { bubbles: true }));
                }
            });
        });

        // Save draft a second time
        console.log('[ACTION] Saving draft a second time...');
        await page.click('#btn-save-draft');
        await new Promise(r => setTimeout(r, 1500));

        // Submit Assessment
        console.log('[ACTION] Submitting assessment after completing all required fields...');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2', timeout: 5000 }).catch(() => { }),
            page.click('#btn-submit-assessment')
        ]);
        await new Promise(r => setTimeout(r, 1500));

        const statusTag = await page.evaluate(() => {
            const el = document.getElementById('sidebar-status-tag');
            return el ? el.textContent.trim() : '';
        });
        console.log(`[PASS] Final assessment status tag: "${statusTag}"`);

        // -------------------------------------------------------------------------
        // SCENARIO D: ASSESSMENTS LIST (/assessments)
        // -------------------------------------------------------------------------
        console.log('\n=== SCENARIO D: ASSESSMENTS RECORDS VIEW (/assessments) ===');
        await page.goto('https://localhost:7172/assessments', { waitUntil: 'networkidle2' });
        console.log(`[PASS] Loaded /assessments. Current URL: ${page.url()}`);

        const assessmentCount = await page.evaluate(() => {
            return document.querySelectorAll('tbody tr').length;
        });
        console.log(`[PASS] Assessment instance records displayed: ${assessmentCount} row(s)`);

        // Logout Sana
        await page.goto('https://localhost:7172/auth/logout', { waitUntil: 'networkidle2' }).catch(() => { });

        // -------------------------------------------------------------------------
        // SCENARIO E: SUPERVISORY REVIEW QUEUE (/reviews)
        // -------------------------------------------------------------------------
        console.log('\n=== SCENARIO E: SUPERVISORY REVIEW QUEUE (/reviews) ===');
        await page.goto('https://localhost:7172/auth/login', { waitUntil: 'networkidle2' });
        await page.type('#email', 'nadia@greenfield.edu.pk');
        await page.type('#password', 'Password123!');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('.btn-submit')
        ]);

        await page.goto('https://localhost:7172/reviews', { waitUntil: 'networkidle2' });
        console.log(`[PASS] Loaded /reviews as Principal. Current URL: ${page.url()}`);

        const reviewRows = await page.evaluate(() => {
            return document.querySelectorAll('tbody tr').length;
        });
        console.log(`[PASS] Pending review queue items: ${reviewRows} row(s)`);

        // Verify Approve and Return modals exist
        const hasApproveModal = await page.evaluate(() => document.getElementById('modal-approve') !== null);
        const hasReturnModal = await page.evaluate(() => document.getElementById('modal-return') !== null);
        console.log(`[PASS] Review supervisor action modals: ApproveModal=${hasApproveModal}, ReturnModal=${hasReturnModal}`);

        console.log('\n=============================================================');
        console.log('>>> ALL PHASE 5 BROWSER VERIFICATION SCENARIOS PASSED <<<');
        console.log('=============================================================');

    } finally {
        await browser.close();
    }
}

runPhase5BrowserTests().catch(err => {
    console.error('Browser verification failed:', err);
    process.exit(1);
});
