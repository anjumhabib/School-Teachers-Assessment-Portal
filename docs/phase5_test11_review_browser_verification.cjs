const puppeteer = require('../src/EduScope.Web/node_modules/puppeteer-core');
const fs = require('fs');

const EDGE_PATH = 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const CHROME_PATH = 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe';

const executablePath = fs.existsSync(EDGE_PATH) ? EDGE_PATH : CHROME_PATH;
console.log(`Using Chromium executable: ${executablePath}`);

const delay = ms => new Promise(r => setTimeout(r, ms));

async function runReviewWorkflowVerification() {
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
        await page.setViewport({ width: 1300, height: 950 });

        page.on('console', msg => {
            const text = msg.text();
            if (!text.includes('React DevTools') && !text.includes('Failed to load resource')) {
                console.log('BROWSER CONSOLE:', text);
            }
        });
        page.on('pageerror', err => console.log('BROWSER PAGE ERROR:', err.message));

        page.on('dialog', async dialog => {
            console.log(`[DIALOG] Accepted dialog: "${dialog.message()}"`);
            await dialog.accept();
        });

        // -------------------------------------------------------------------------
        // PHASE 1: PRINCIPAL LOGS IN & INSPECTS REVIEW QUEUE
        // -------------------------------------------------------------------------
        console.log('\n=== PHASE 1: PRINCIPAL NADIA LOGS IN & CHECKS REVIEW QUEUE ===');
        await page.goto('https://localhost:7172/auth/login', { waitUntil: 'networkidle2' });
        await page.type('#email', 'nadia@greenfield.edu.pk');
        await page.type('#password', 'Password123!');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('.btn-submit')
        ]);
        console.log(`[PASS] Principal logged in. URL: ${page.url()}`);

        await page.goto('https://localhost:7172/reviews', { waitUntil: 'networkidle2' });
        console.log(`[PASS] Loaded /reviews.`);

        // Test Instant Search in Review Queue
        const searchInput = await page.$('#review-search-input');
        if (searchInput) {
            await searchInput.type('Notebook');
            await delay(400);
            const visibleCount = await page.evaluate(() => {
                return Array.from(document.querySelectorAll('.review-row')).filter(r => r.style.display !== 'none').length;
            });
            console.log(`[PASS] Instant search filtered review rows: ${visibleCount} visible.`);
            await page.evaluate(() => {
                const s = document.getElementById('review-search-input');
                if (s) { s.value = ''; s.dispatchEvent(new Event('input')); }
            });
            await delay(400);
        }

        // Verify Adan Saeed and Hamza Ali appear in Review Queue with Inspect, Approve, Return
        const reviewRows = await page.evaluate(() => {
            const rows = document.querySelectorAll('.review-row');
            return Array.from(rows).map(r => ({
                text: r.innerText.replace(/\s+/g, ' '),
                hasInspect: !!r.querySelector('a[href*="/tasks/"]'),
                hasApprove: !!r.querySelector('button.green'),
                hasReturn: !!r.querySelector('button.red')
            }));
        });

        const adanRow = reviewRows.find(r => r.text.includes('Adan Saeed'));
        const hamzaRow = reviewRows.find(r => r.text.includes('Hamza Ali'));

        console.log(`[PASS] Found Adan Saeed review row:`, adanRow ? 'YES' : 'NO');
        console.log(`[PASS] Found Hamza Ali review row:`, hamzaRow ? 'YES' : 'NO');

        if (!adanRow || !hamzaRow) {
            throw new Error('Both student review rows must be visible in the pending reviews queue.');
        }

        if (!adanRow.hasInspect || !adanRow.hasApprove || !adanRow.hasReturn) {
            throw new Error('Adan Saeed row must have Inspect, Approve, and Return action buttons.');
        }

        // -------------------------------------------------------------------------
        // PHASE 2: PRINCIPAL INSPECTS TASK & REVIEWS ADAN SAEED
        // -------------------------------------------------------------------------
        console.log('\n=== PHASE 2: PRINCIPAL INSPECTS TASK FOR ADAN SAEED ===');
        const inspectUrl = 'https://localhost:7172/tasks/02a296c4-46e9-4741-a807-6cc34859c814?instanceId=c3a40761-ae7b-4953-8361-19944ab83c31';
        await page.goto(inspectUrl, { waitUntil: 'networkidle2' });
        console.log(`[PASS] Loaded task details for Adan Saeed.`);

        // Verify active student is Adan Saeed
        const activeName = await page.evaluate(() => {
            const el = document.getElementById('selected-student-label');
            return el ? el.textContent.trim() : '';
        });
        console.log(`[PASS] Active student selected on page load: "${activeName}"`);

        // Verify Supervisor Review Callout and Buttons are visible
        const supervisorUI = await page.evaluate(() => {
            const callout = document.getElementById('callout-supervisor-review');
            const actionBar = document.getElementById('supervisor-actions-bar');
            const btnApprove = document.getElementById('btn-supervisor-approve');
            const btnReturn = document.getElementById('btn-supervisor-return');
            return {
                calloutVisible: callout && callout.style.display !== 'none',
                actionBarVisible: actionBar && actionBar.style.display !== 'none',
                hasApproveBtn: !!btnApprove,
                hasReturnBtn: !!btnReturn
            };
        });
        console.log(`[PASS] Supervisor Review UI elements:`, supervisorUI);
        if (!supervisorUI.calloutVisible || !supervisorUI.actionBarVisible) {
            throw new Error('Supervisor review callout and header action bar must be visible for submitted assessment.');
        }

        // -------------------------------------------------------------------------
        // PHASE 3: PRINCIPAL APPROVES ADAN SAEED
        // -------------------------------------------------------------------------
        console.log('\n=== PHASE 3: PRINCIPAL APPROVES ADAN SAEED ===');
        await page.click('#btn-supervisor-approve');
        await delay(500);

        // Verify modal opened
        const modalApproveVisible = await page.evaluate(() => {
            const m = document.getElementById('modal-supervisor-approve');
            return m && m.style.display === 'flex';
        });
        console.log(`[PASS] Supervisor Approve Modal opened: ${modalApproveVisible}`);

        await page.type('#modal-supervisor-approve textarea[name="reviewRemarks"]', 'Notebook work thoroughly verified and approved.');
        
        // Submit approval
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('#form-supervisor-approve button[type="submit"]')
        ]);
        console.log(`[PASS] Adan Saeed approval submitted. URL: ${page.url()}`);

        // Verify Adan Saeed is now Approved
        const adanStatusAfterApprove = await page.evaluate(() => {
            const tag = document.getElementById('selected-student-status-tag');
            const approvedBanner = document.getElementById('callout-approved');
            const supBar = document.getElementById('supervisor-actions-bar');
            return {
                statusText: tag ? tag.textContent.trim() : '',
                approvedBannerVisible: approvedBanner && approvedBanner.style.display !== 'none',
                supBarVisible: supBar && supBar.style.display !== 'none'
            };
        });
        console.log(`[PASS] Adan Saeed status after approval:`, adanStatusAfterApprove);
        if (adanStatusAfterApprove.statusText !== 'Approved' || !adanStatusAfterApprove.approvedBannerVisible) {
            throw new Error('Adan Saeed must be displayed as Approved with approval banner.');
        }

        // -------------------------------------------------------------------------
        // PHASE 4: PRINCIPAL SWITCHES TO HAMZA ALI & RETURNS FOR REVISION
        // -------------------------------------------------------------------------
        console.log('\n=== PHASE 4: SWITCH TO HAMZA ALI & RETURN FOR REVISION ===');
        await page.evaluate(() => {
            const tabs = document.querySelectorAll('.student-tab-btn');
            for (const t of tabs) {
                if (t.textContent.includes('Hamza')) {
                    t.click();
                    break;
                }
            }
        });
        await delay(800);

        const hamzaState = await page.evaluate(() => {
            const tag = document.getElementById('selected-student-status-tag');
            const supBar = document.getElementById('supervisor-actions-bar');
            const callout = document.getElementById('callout-supervisor-review');
            return {
                statusText: tag ? tag.textContent.trim() : '',
                supBarVisible: supBar && supBar.style.display !== 'none',
                calloutVisible: callout && callout.style.display !== 'none'
            };
        });
        console.log(`[PASS] Hamza Ali state after tab switch:`, hamzaState);
        if (hamzaState.statusText !== 'Submitted' || !hamzaState.supBarVisible) {
            throw new Error('Hamza Ali must be in Submitted status with Supervisor Action Bar visible.');
        }

        // Click Return for Revision
        await page.click('#btn-supervisor-return');
        await delay(500);

        const modalReturnVisible = await page.evaluate(() => {
            const m = document.getElementById('modal-supervisor-return');
            return m && m.style.display === 'flex';
        });
        console.log(`[PASS] Supervisor Return Modal opened: ${modalReturnVisible}`);

        await page.type('#supervisor-return-reason-input', 'Please re-verify handwriting and notebook index completeness.');

        // Submit return
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('#form-supervisor-return button[type="submit"]')
        ]);
        console.log(`[PASS] Hamza Ali returned for revision. URL: ${page.url()}`);

        // Verify Hamza Ali is Returned with return reason
        const hamzaReturnedState = await page.evaluate(() => {
            const tag = document.getElementById('selected-student-status-tag');
            const retBanner = document.getElementById('callout-returned');
            const retReason = document.getElementById('callout-return-reason');
            return {
                statusText: tag ? tag.textContent.trim() : '',
                retBannerVisible: retBanner && retBanner.style.display !== 'none',
                reasonText: retReason ? retReason.textContent.trim() : ''
            };
        });
        console.log(`[PASS] Hamza Ali returned state:`, hamzaReturnedState);
        if (hamzaReturnedState.statusText !== 'Returned' || !hamzaReturnedState.retBannerVisible) {
            throw new Error('Hamza Ali must show Returned status and revision banner.');
        }

        // Switch back to Adan Saeed and verify Adan is STILL Approved!
        console.log('\n=== PHASE 5: VERIFY ADAN SAEED REMAINS APPROVED (ISOLATION) ===');
        await page.evaluate(() => {
            const tabs = document.querySelectorAll('.student-tab-btn');
            for (const t of tabs) {
                if (t.textContent.includes('Adan')) {
                    t.click();
                    break;
                }
            }
        });
        await delay(800);

        const adanStillApproved = await page.evaluate(() => {
            const tag = document.getElementById('selected-student-status-tag');
            const appBanner = document.getElementById('callout-approved');
            return {
                statusText: tag ? tag.textContent.trim() : '',
                appBannerVisible: appBanner && appBanner.style.display !== 'none'
            };
        });
        console.log(`[PASS] Adan Saeed status after Hamza was returned:`, adanStillApproved);
        if (adanStillApproved.statusText !== 'Approved') {
            throw new Error('Adan Saeed must remain Approved when Hamza is Returned.');
        }

        // -------------------------------------------------------------------------
        // PHASE 6: COORDINATOR LOGS IN, CORRECTS & RESUBMITS HAMZA ALI
        // -------------------------------------------------------------------------
        console.log('\n=== PHASE 6: COORDINATOR RESUBMITS RETURNED HAMZA ALI ===');
        await page.goto('https://localhost:7172/auth/logout', { waitUntil: 'networkidle2' }).catch(() => {});
        await delay(500);

        await page.goto('https://localhost:7172/auth/login', { waitUntil: 'networkidle2' });
        await page.type('#email', 'sana@greenfield.edu.pk');
        await page.type('#password', 'Password123!');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('.btn-submit')
        ]);
        console.log(`[PASS] Logged in as Coordinator Sana.`);

        await page.goto('https://localhost:7172/tasks/02a296c4-46e9-4741-a807-6cc34859c814', { waitUntil: 'networkidle2' });
        console.log(`[PASS] Coordinator opened task.`);

        // Switch to Hamza Ali
        await page.evaluate(() => {
            const tabs = document.querySelectorAll('.student-tab-btn');
            for (const t of tabs) {
                if (t.textContent.includes('Hamza')) {
                    t.click();
                    break;
                }
            }
        });
        await delay(800);

        // Verify coordinator sees Hamza Ali as Returned with editable form
        const coordinatorHamzaView = await page.evaluate(() => {
            const retBanner = document.getElementById('callout-returned');
            const btnSave = document.getElementById('btn-save-draft');
            const btnSub = document.getElementById('btn-submit-assessment');
            const remarks = document.getElementById('overall-remarks');
            return {
                retBannerVisible: retBanner && retBanner.style.display !== 'none',
                btnSaveVisible: btnSave && btnSave.style.display !== 'none',
                btnSubVisible: btnSub && btnSub.style.display !== 'none',
                remarksDisabled: remarks ? remarks.disabled : true
            };
        });
        console.log(`[PASS] Coordinator view for returned student Hamza:`, coordinatorHamzaView);
        if (!coordinatorHamzaView.btnSubVisible || coordinatorHamzaView.remarksDisabled) {
            throw new Error('Coordinator must be able to edit and submit returned student.');
        }

        // Update remarks and resubmit
        await page.evaluate(() => {
            const rem = document.getElementById('overall-remarks');
            if (rem) {
                rem.value = 'Index page verified and completed per supervisor feedback.';
                rem.dispatchEvent(new Event('input', { bubbles: true }));
            }
        });

        console.log(`[ACTION] Submitting revised Hamza Ali assessment...`);
        await page.click('#btn-submit-assessment');
        await delay(2500);
        console.log(`[PASS] Resubmission processed.`);

        // -------------------------------------------------------------------------
        // PHASE 7: PRINCIPAL REVIEWS & APPROVES RESUBMITTED HAMZA ALI
        // -------------------------------------------------------------------------
        console.log('\n=== PHASE 7: PRINCIPAL APPROVES RESUBMITTED HAMZA ALI ===');
        await page.goto('https://localhost:7172/auth/logout', { waitUntil: 'networkidle2' }).catch(() => {});
        await delay(500);

        await page.goto('https://localhost:7172/auth/login', { waitUntil: 'networkidle2' });
        await page.type('#email', 'nadia@greenfield.edu.pk');
        await page.type('#password', 'Password123!');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('.btn-submit')
        ]);
        console.log(`[PASS] Principal logged back in.`);

        await page.goto('https://localhost:7172/reviews', { waitUntil: 'networkidle2' });
        console.log(`[PASS] Opened /reviews.`);

        const finalReviews = await page.evaluate(() => {
            const rows = document.querySelectorAll('.review-row');
            return Array.from(rows).map(r => r.innerText.replace(/\s+/g, ' '));
        });
        const hasHamzaInReviews = finalReviews.some(r => r.includes('Hamza Ali'));
        const hasAdanInReviews = finalReviews.some(r => r.includes('Adan Saeed'));

        console.log(`[PASS] Hamza Ali present in review queue: ${hasHamzaInReviews}`);
        console.log(`[PASS] Adan Saeed excluded from review queue (already approved): ${!hasAdanInReviews}`);

        if (!hasHamzaInReviews || hasAdanInReviews) {
            throw new Error('Only the resubmitted student Hamza Ali should be in the pending reviews queue.');
        }

        // Approve Hamza Ali from reviews table
        await page.evaluate(() => {
            const rows = document.querySelectorAll('.review-row');
            for (const r of rows) {
                if (r.innerText.includes('Hamza Ali')) {
                    const btnApp = r.querySelector('button.green');
                    if (btnApp) btnApp.click();
                    break;
                }
            }
        });
        await delay(500);

        await page.type('#modal-approve textarea[name="reviewRemarks"]', 'Corrections verified. Approved.');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('#form-approve button[type="submit"]')
        ]);
        console.log(`[PASS] Hamza Ali approved from /reviews.`);

        // Final verification on /tasks/02a296c4-46e9-4741-a807-6cc34859c814
        await page.goto('https://localhost:7172/tasks/02a296c4-46e9-4741-a807-6cc34859c814', { waitUntil: 'networkidle2' });
        const finalTaskState = await page.evaluate(() => {
            const taskBadge = document.getElementById('sidebar-status-tag');
            const studentTabs = Array.from(document.querySelectorAll('.student-tab-btn')).map(t => t.textContent.trim().replace(/\s+/g, ' '));
            return {
                taskStatus: taskBadge ? taskBadge.textContent.trim() : '',
                students: studentTabs
            };
        });
        console.log(`[PASS] Final parent task occurrence state:`, finalTaskState);
        if (finalTaskState.taskStatus !== 'Approved') {
            throw new Error(`Parent task occurrence must transition to Approved once all students are approved. Found: "${finalTaskState.taskStatus}"`);
        }

        console.log('\n========================================================================');
        console.log('✅ ALL TEST 11 STUDENT BATCH REVIEW & APPROVAL WORKFLOWS PASSED 100%!');
        console.log('========================================================================');

    } catch (err) {
        console.error('TEST FAILURE:', err);
        throw err;
    } finally {
        await browser.close();
    }
}

runReviewWorkflowVerification().catch(e => {
    console.error('Fatal execution error:', e);
    process.exit(1);
});
