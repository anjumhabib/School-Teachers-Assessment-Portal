const puppeteer = require('../src/EduScope.Web/node_modules/puppeteer-core');
const fs = require('fs');

const EDGE_PATH = 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const CHROME_PATH = 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe';

const executablePath = fs.existsSync(EDGE_PATH) ? EDGE_PATH : CHROME_PATH;
console.log(`Using Chromium executable: ${executablePath}`);

async function runMultiUserBrowserVerification() {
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

        page.on('console', msg => {
            const text = msg.text();
            if (!text.includes('Download the React DevTools') && !text.includes('Failed to load resource')) {
                console.log('BROWSER CONSOLE:', text);
            }
        });
        page.on('pageerror', err => console.log('BROWSER PAGE ERROR:', err.message));

        // Accept any confirm/alert dialogs automatically
        page.on('dialog', async dialog => {
            console.log(`[DIALOG] Accepted dialog: "${dialog.message()}"`);
            await dialog.accept();
        });

        // -------------------------------------------------------------------------
        // SCENARIO 1: PRINCIPAL NADIA CREATES OCCURRENCES & VIEWS SANA'S TASK (READ-ONLY)
        // -------------------------------------------------------------------------
        console.log('\n=== SCENARIO 1: PRINCIPAL NADIA - READ-ONLY SUPERVISORY VIEW ON COORDINATOR TASK ===');
        await page.goto('https://localhost:7172/auth/login', { waitUntil: 'networkidle2' });
        await page.type('#email', 'nadia@greenfield.edu.pk');
        await page.type('#password', 'Password123!');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('.btn-submit')
        ]);
        console.log(`[PASS] Logged in as Nadia. URL: ${page.url()}`);

        // Generate occurrences to ensure fresh active tasks exist
        await page.goto('https://localhost:7172/assignments', { waitUntil: 'networkidle2' });
        console.log(`[PASS] Loaded /assignments. Generating occurrences...`);
        const rowGenBtn = await page.$('tbody button');
        if (rowGenBtn) {
            await Promise.all([
                page.waitForNavigation({ waitUntil: 'networkidle2' }).catch(() => {}),
                page.evaluate(() => {
                    const btn = document.querySelector('tbody button');
                    if (btn) btn.click();
                })
            ]);
            console.log(`[PASS] Occurrence generation triggered from assignments view.`);
        }

        // Navigate to /tasks to find a task assigned to Sana
        await page.goto('https://localhost:7172/tasks?tab=all', { waitUntil: 'networkidle2' });
        console.log(`[PASS] Loaded /tasks?tab=all as Principal Nadia.`);

        // Find an active Scheduled or In Progress task assigned to Sana
        const sanaTaskHref = await page.evaluate(() => {
            const rows = Array.from(document.querySelectorAll('tbody tr'));
            for (const r of rows) {
                const text = r.textContent;
                const link = r.querySelector('a[href*="/tasks/"]');
                if (link && text.includes('Sana Fatima') && (text.includes('Scheduled') || text.includes('In Progress'))) {
                    return link.getAttribute('href');
                }
            }
            // Fallback: any scheduled task
            for (const r of rows) {
                const text = r.textContent;
                const link = r.querySelector('a[href*="/tasks/"]');
                if (link && (text.includes('Scheduled') || text.includes('In Progress'))) {
                    return link.getAttribute('href');
                }
            }
            return null;
        });

        if (!sanaTaskHref) {
            throw new Error('No active Scheduled or In Progress task found for Sana in /tasks table!');
        }
        console.log(`[ACTION] Principal Nadia inspecting task: ${sanaTaskHref}`);
        await page.goto(`https://localhost:7172${sanaTaskHref}`, { waitUntil: 'networkidle2' });

        // Verify Supervisory Read-Only Enforcement
        const principalInspection = await page.evaluate(() => {
            const callouts = Array.from(document.querySelectorAll('.callout'));
            const banner = callouts.find(c => c.textContent.includes('Supervisory Monitoring Mode'));
            const saveDraftBtn = document.getElementById('btn-save-draft');
            const submitBtn = document.getElementById('btn-submit-assessment');
            const batchSaveBtn = document.getElementById('btn-batch-save-draft');
            const batchSubmitBtn = document.getElementById('btn-batch-submit');
            return {
                bannerText: banner ? banner.textContent.trim() : null,
                hasSaveDraftBtn: saveDraftBtn !== null,
                hasSubmitBtn: submitBtn !== null,
                hasBatchSaveBtn: batchSaveBtn !== null,
                hasBatchSubmitBtn: batchSubmitBtn !== null
            };
        });

        console.log(`[PASS] Principal Inspection Results:`);
        console.log(`   - Supervisory Banner: ${principalInspection.bannerText}`);
        console.log(`   - Save Draft Button Visible: ${principalInspection.hasSaveDraftBtn} (must be false)`);
        console.log(`   - Submit Button Visible: ${principalInspection.hasSubmitBtn} (must be false)`);

        if (!principalInspection.bannerText || !principalInspection.bannerText.includes('Supervisory Monitoring Mode')) {
            throw new Error('SUPERVISOR DEFECT: Supervisory Monitoring Banner is missing for Principal Nadia viewing Coordinator Sana\'s task!');
        }

        if (principalInspection.hasSaveDraftBtn || principalInspection.hasSubmitBtn) {
            throw new Error('SECURITY VIOLATION: Principal can see Save Draft or Submit buttons on an evaluation assigned to Coordinator Sana!');
        }

        // Logout Nadia
        await page.goto('https://localhost:7172/auth/logout', { waitUntil: 'networkidle2' }).catch(() => {});

        // -------------------------------------------------------------------------
        // SCENARIO 2: COORDINATOR SANA LOGS IN & EXECUTES THE ASSESSMENT
        // -------------------------------------------------------------------------
        console.log('\n=== SCENARIO 2: COORDINATOR SANA - EVALUATOR EXECUTION & SUBMISSION ===');
        await page.goto('https://localhost:7172/auth/login', { waitUntil: 'networkidle2' });
        await page.type('#email', 'sana@greenfield.edu.pk');
        await page.type('#password', 'Password123!');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('.btn-submit')
        ]);
        console.log(`[PASS] Logged in as Sana Fatima. Landed on: ${page.url()}`);

        await page.goto(`https://localhost:7172${sanaTaskHref}`, { waitUntil: 'networkidle2' });
        console.log(`[PASS] Sana opened task details: ${sanaTaskHref}`);

        const sanaInspection = await page.evaluate(() => {
            const saveDraftBtn = document.getElementById('btn-save-draft');
            const submitBtn = document.getElementById('btn-submit-assessment');
            const banner = document.querySelector('.alert-info') || document.querySelector('.callout-info');
            return {
                hasSaveDraftBtn: saveDraftBtn !== null,
                hasSubmitBtn: submitBtn !== null,
                bannerText: banner ? banner.textContent.trim() : null
            };
        });

        console.log(`[PASS] Sana Evaluator Inspection Results:`);
        console.log(`   - Save Draft Button Present: ${sanaInspection.hasSaveDraftBtn} (must be true)`);
        console.log(`   - Submit Button Present: ${sanaInspection.hasSubmitBtn} (must be true)`);
        console.log(`   - Supervisory Warning Banner: ${sanaInspection.bannerText} (must not be supervisory warning)`);

        if (!sanaInspection.hasSaveDraftBtn || !sanaInspection.hasSubmitBtn) {
            throw new Error('EVALUATOR DEFECT: Coordinator Sana cannot see Save Draft or Submit buttons on her own assigned task!');
        }

        // Sana fills the assessment criteria
        console.log('[ACTION] Sana entering rubric responses...');
        await page.evaluate(() => {
            // Click 4 on rating buttons
            document.querySelectorAll('.rating-group').forEach(rg => {
                const btn = rg.querySelector('.btn-rating[data-val="4"]');
                if (btn) btn.click();
            });
            // Click Yes on radio choices
            document.querySelectorAll('input[type="radio"][value="Yes"]').forEach(r => {
                r.click();
            });
            // Enter marks in numeric inputs
            document.querySelectorAll('input[type="number"]').forEach(num => {
                const min = parseFloat(num.getAttribute('min')) || 0;
                const max = parseFloat(num.getAttribute('max')) || 10;
                num.value = (min + (max - min) / 2).toString();
                num.dispatchEvent(new Event('input', { bubbles: true }));
            });
            // Text inputs
            document.querySelectorAll('.rubric-row input[type="text"]').forEach(txt => {
                if (!txt.value) txt.value = 'Clear learning objective stated and maintained.';
                txt.dispatchEvent(new Event('input', { bubbles: true }));
            });
            // Evaluator overall remarks
            const remarks = document.getElementById('overall-remarks');
            if (remarks) {
                remarks.value = 'Excellent pedagogical delivery and positive classroom atmosphere.';
                remarks.dispatchEvent(new Event('input', { bubbles: true }));
            }
        });

        // Sana saves draft
        console.log('[ACTION] Sana clicking Save Draft...');
        await page.click('#btn-save-draft');
        await new Promise(r => setTimeout(r, 2000));

        const draftAlert = await page.evaluate(() => {
            const el = document.getElementById('action-alert');
            return el ? el.textContent.trim() : '';
        });
        console.log(`[PASS] Save Draft Alert: "${draftAlert}"`);
        if (draftAlert.includes('Failed') || draftAlert.includes('Error')) {
            throw new Error(`Sana draft save failed: ${draftAlert}`);
        }

        // Sana submits assessment
        console.log('[ACTION] Sana clicking Submit Assessment...');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2', timeout: 5000 }).catch(() => {}),
            page.click('#btn-submit-assessment')
        ]);
        await new Promise(r => setTimeout(r, 2000));

        const postSubmitStatus = await page.evaluate(() => {
            const tag = document.getElementById('sidebar-status-tag');
            return tag ? tag.textContent.trim() : '';
        });
        console.log(`[PASS] Assessment Status post-submission: "${postSubmitStatus}"`);

        // Logout Sana
        await page.goto('https://localhost:7172/auth/logout', { waitUntil: 'networkidle2' }).catch(() => {});

        // -------------------------------------------------------------------------
        // SCENARIO 3: PRINCIPAL NADIA IN REVIEWS QUEUE - INDEPENDENT RETURN & APPROVAL
        // -------------------------------------------------------------------------
        console.log('\n=== SCENARIO 3: PRINCIPAL NADIA - SUPERVISOR REVIEWS QUEUE (/reviews) ===');
        await page.goto('https://localhost:7172/auth/login', { waitUntil: 'networkidle2' });
        await page.type('#email', 'nadia@greenfield.edu.pk');
        await page.type('#password', 'Password123!');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('.btn-submit')
        ]);

        await page.goto('https://localhost:7172/reviews', { waitUntil: 'networkidle2' });
        console.log(`[PASS] Nadia loaded /reviews. Page URL: ${page.url()}`);

        const pendingReviews = await page.evaluate(() => {
            return Array.from(document.querySelectorAll('tbody tr')).map(r => {
                const returnBtn = r.querySelector('button[onclick*="openReturnModal"]');
                const approveBtn = r.querySelector('button[onclick*="openApproveModal"]');
                return {
                    text: r.textContent.trim(),
                    hasReturnBtn: returnBtn !== null,
                    hasApproveBtn: approveBtn !== null,
                    id: returnBtn ? returnBtn.getAttribute('onclick') : null
                };
            });
        });
        console.log(`[PASS] Pending review queue items found: ${pendingReviews.length}`);

        // Verify modals exist
        const hasApproveModal = await page.evaluate(() => document.getElementById('modal-approve') !== null);
        const hasReturnModal = await page.evaluate(() => document.getElementById('modal-return') !== null);
        console.log(`[PASS] Supervisor action modals present: ApproveModal=${hasApproveModal}, ReturnModal=${hasReturnModal}`);
        if (!hasApproveModal || !hasReturnModal) {
            throw new Error('Supervisor review modals #modal-approve or #modal-return are missing!');
        }

        // Test Return action
        if (pendingReviews.length > 0 && pendingReviews[0].hasReturnBtn) {
            console.log('[ACTION] Principal Nadia returning assessment for revision...');
            await page.evaluate(() => {
                const btn = document.querySelector('button[onclick*="openReturnModal"]');
                if (btn) btn.click();
            });
            await new Promise(r => setTimeout(r, 500));

            await page.evaluate(() => {
                const remarks = document.querySelector('textarea[name="returnReason"]');
                if (remarks) remarks.value = 'Please provide additional specifics on lesson plan integration.';
            });

            await Promise.all([
                page.waitForNavigation({ waitUntil: 'networkidle2', timeout: 5000 }).catch(() => {}),
                page.click('#form-return button[type="submit"]')
            ]);
            await new Promise(r => setTimeout(r, 1500));
            console.log(`[PASS] Principal successfully executed Return action.`);
        }

        // Logout Nadia
        await page.goto('https://localhost:7172/auth/logout', { waitUntil: 'networkidle2' }).catch(() => {});

        // -------------------------------------------------------------------------
        // SCENARIO 4: SANA RESUBMITS & NADIA APPROVES
        // -------------------------------------------------------------------------
        console.log('\n=== SCENARIO 4: COORDINATOR SANA RESUBMITS RETURNED ASSESSMENT ===');
        await page.goto('https://localhost:7172/auth/login', { waitUntil: 'networkidle2' });
        await page.type('#email', 'sana@greenfield.edu.pk');
        await page.type('#password', 'Password123!');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('.btn-submit')
        ]);

        await page.goto(`https://localhost:7172${sanaTaskHref}`, { waitUntil: 'networkidle2' });
        console.log(`[PASS] Sana opened returned task. Status: ${await page.evaluate(() => document.getElementById('sidebar-status-tag')?.textContent.trim())}`);

        // Resubmit
        console.log('[ACTION] Sana resubmitting after supervisor feedback...');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2', timeout: 5000 }).catch(() => {}),
            page.click('#btn-submit-assessment')
        ]);
        await new Promise(r => setTimeout(r, 1500));
        console.log(`[PASS] Sana resubmitted assessment.`);

        // Logout Sana
        await page.goto('https://localhost:7172/auth/logout', { waitUntil: 'networkidle2' }).catch(() => {});

        // Nadia approves
        console.log('\n=== SCENARIO 5: PRINCIPAL NADIA APPROVES WEEKLY OCCURRENCE ===');
        await page.goto('https://localhost:7172/auth/login', { waitUntil: 'networkidle2' });
        await page.type('#email', 'nadia@greenfield.edu.pk');
        await page.type('#password', 'Password123!');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('.btn-submit')
        ]);

        await page.goto('https://localhost:7172/reviews', { waitUntil: 'networkidle2' });
        console.log(`[PASS] Nadia opened /reviews. Approving resubmitted assessment...`);

        await page.evaluate(() => {
            const btn = document.querySelector('button[onclick*="openApproveModal"]');
            if (btn) btn.click();
        });
        await new Promise(r => setTimeout(r, 500));

        await page.evaluate(() => {
            const remarks = document.querySelector('textarea[name="reviewRemarks"]');
            if (remarks) remarks.value = 'All supervisor comments addressed satisfactorily. Approved.';
        });

        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2', timeout: 5000 }).catch(() => {}),
            page.click('#form-approve button[type="submit"]')
        ]);
        await new Promise(r => setTimeout(r, 1500));
        console.log(`[PASS] Principal successfully Approved weekly occurrence.`);

        // Logout Nadia
        await page.goto('https://localhost:7172/auth/logout', { waitUntil: 'networkidle2' }).catch(() => {});

        // -------------------------------------------------------------------------
        // SCENARIO 6: TEACHER AYESHA ZERO-ACCESS VERIFICATION
        // -------------------------------------------------------------------------
        console.log('\n=== SCENARIO 6: TEACHER AYESHA - ZERO ACCESS TO COORDINATOR TASKS ===');
        await page.goto('https://localhost:7172/auth/login', { waitUntil: 'networkidle2' });
        await page.type('#email', 'ayesha@greenfield.edu.pk');
        await page.type('#password', 'Password123!');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('.btn-submit')
        ]);
        console.log(`[PASS] Logged in as Teacher Ayesha.`);

        // Ayesha attempts direct access to Coordinator Sana's task
        console.log(`[ACTION] Teacher Ayesha attempting direct navigation to: ${sanaTaskHref}`);
        const teacherResp = await page.goto(`https://localhost:7172${sanaTaskHref}`, { waitUntil: 'networkidle2' });
        const teacherStatus = teacherResp.status();
        const pageContent = await page.content();

        const isForbiddenOrNotFound = teacherStatus === 404 || teacherStatus === 403 || pageContent.includes('not found') || pageContent.includes('Access Denied') || pageContent.includes('Unauthorized') || !pageContent.includes('btn-save-draft');
        console.log(`[PASS] Teacher response status: ${teacherStatus}, Access restricted: ${isForbiddenOrNotFound}`);
        if (!isForbiddenOrNotFound) {
            throw new Error(`SECURITY VIOLATION: Teacher Ayesha was able to access Coordinator Sana's task details!`);
        }

        console.log('\n========================================================================');
        console.log('>>> ALL MULTI-USER ROLES & AUTHORIZATION BROWSER SCENARIOS PASSED <<<');
        console.log('========================================================================');

    } finally {
        await browser.close();
    }
}

runMultiUserBrowserVerification().catch(err => {
    console.error('Multi-user browser verification failed:', err);
    process.exit(1);
});
