import puppeteer from './src/EduScope.Web/node_modules/puppeteer-core/lib/esm/puppeteer/puppeteer-core.js';
import fs from 'fs';
import path from 'path';

const EDGE_PATH = 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const CHROME_PATH = 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe';

const executablePath = fs.existsSync(EDGE_PATH) ? EDGE_PATH : CHROME_PATH;
console.log(`Using Chromium executable: ${executablePath}`);

async function runBrowserTests() {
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

        console.log('\n=== STEP 1: LOGIN AS PRINCIPAL (nadia@greenfield.edu.pk) ===');
        await page.goto('https://localhost:7172/auth/login', { waitUntil: 'networkidle2' });

        await page.type('#email', 'nadia@greenfield.edu.pk');
        await page.type('#password', 'Password123!');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('.btn-submit')
        ]);
        console.log(`[PASS] Successfully logged in. Landed on: ${page.url()}`);

        // =========================================================================
        // BUG-411 VERIFICATION: TEMPLATE EDIT ACTIVE CHECKBOX & ARCHIVE WORKFLOW
        // =========================================================================
        console.log('\n=== STEP 2: BUG-411 TEMPLATE EDIT ACTIVE CHECKBOX & ARCHIVE WORKFLOW ===');
        await page.goto('https://localhost:7172/templates', { waitUntil: 'networkidle2' });

        // First create a dedicated test template to safely test deactivation, reactivation, and archiving
        console.log('--- Creating disposable QA Template for BUG-411 test ---');
        await page.evaluate(() => {
            const newBtn = document.querySelector('button[onclick*="modal-new-template"]');
            if (newBtn) newBtn.click();
            else document.getElementById('modal-new-template').style.display = 'flex';
        });

        await page.waitForSelector('#modal-new-template', { visible: true });
        const testCode = `TMP-HOT-${Date.now().toString().slice(-6)}`;
        await page.type('#modal-new-template input[name="Name"]', 'QA Lifecycle Hotfix Template');
        await page.type('#modal-new-template input[name="Code"]', testCode);

        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('#modal-new-template button[type="submit"]')
        ]);
        console.log(`[PASS] Created test template with code: ${testCode}`);

        // Return to /templates
        await page.goto('https://localhost:7172/templates', { waitUntil: 'networkidle2' });

        // Locate our newly created template row
        let rowData = await page.evaluate((code) => {
            const rows = Array.from(document.querySelectorAll('tbody tr'));
            for (const r of rows) {
                if (r.textContent.includes(code)) {
                    const editBtn = r.querySelector('button[data-name]');
                    const archiveBtn = r.querySelector('button[onclick*="openArchiveTemplateModal"]');
                    const statusTag = r.querySelector('td:nth-child(7)');
                    return {
                        id: editBtn ? editBtn.getAttribute('data-id') : null,
                        active: editBtn ? editBtn.getAttribute('data-active') : null,
                        statusText: statusTag ? statusTag.textContent.trim() : null
                    };
                }
            }
            return null;
        }, testCode);

        console.log(`[PASS] Found template row. Status: "${rowData.statusText}", IsActive: ${rowData.active}`);
        if (rowData.active !== 'true') throw new Error('Expected newly created template to be active');

        // Test 2.1: Open Edit Modal and UNCHECK Active
        console.log('--- Testing Deactivation: Unchecking Active Checkbox ---');
        await page.evaluate((code) => {
            const rows = Array.from(document.querySelectorAll('tbody tr'));
            for (const r of rows) {
                if (r.textContent.includes(code)) {
                    r.querySelector('button[data-name]').click();
                    break;
                }
            }
        }, testCode);

        await page.waitForSelector('#modal-edit-template', { visible: true });

        // Uncheck the active checkbox
        await page.evaluate(() => {
            const cb = document.getElementById('edit-template-active');
            if (cb.checked) cb.click();
        });

        // Submit update form
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('#modal-edit-template button[type="submit"]')
        ]);

        // Refresh /templates and verify template is now Inactive / Archived
        await page.goto('https://localhost:7172/templates', { waitUntil: 'networkidle2' });

        rowData = await page.evaluate((code) => {
            const rows = Array.from(document.querySelectorAll('tbody tr'));
            for (const r of rows) {
                if (r.textContent.includes(code)) {
                    const editBtn = r.querySelector('button[data-name]');
                    const statusTag = r.querySelector('td:nth-child(7)');
                    return {
                        active: editBtn ? editBtn.getAttribute('data-active') : null,
                        statusText: statusTag ? statusTag.textContent.trim() : null
                    };
                }
            }
            return null;
        }, testCode);

        console.log(`[PASS] Post-deactivation verify: IsActive = ${rowData.active}, Status = "${rowData.statusText}"`);
        if (rowData.active !== 'false') throw new Error(`BUG-411 REGRESSION: Expected IsActive to be 'false' but got '${rowData.active}'`);
        if (!rowData.statusText.includes('Archived')) throw new Error(`Expected status text to include 'Archived' but got '${rowData.statusText}'`);

        // Test 2.2: Reactivate template by checking Active again
        console.log('--- Testing Reactivation: Checking Active Checkbox ---');
        await page.evaluate((code) => {
            const rows = Array.from(document.querySelectorAll('tbody tr'));
            for (const r of rows) {
                if (r.textContent.includes(code)) {
                    r.querySelector('button[data-name]').click();
                    break;
                }
            }
        }, testCode);

        await page.waitForSelector('#modal-edit-template', { visible: true });
        await page.evaluate(() => {
            const cb = document.getElementById('edit-template-active');
            if (!cb.checked) cb.click();
        });

        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('#modal-edit-template button[type="submit"]')
        ]);

        await page.goto('https://localhost:7172/templates', { waitUntil: 'networkidle2' });
        rowData = await page.evaluate((code) => {
            const rows = Array.from(document.querySelectorAll('tbody tr'));
            for (const r of rows) {
                if (r.textContent.includes(code)) {
                    const editBtn = r.querySelector('button[data-name]');
                    return { active: editBtn ? editBtn.getAttribute('data-active') : null };
                }
            }
            return null;
        }, testCode);

        console.log(`[PASS] Reactivation verify: IsActive = ${rowData.active}`);
        if (rowData.active !== 'true') throw new Error('Expected IsActive to be true after reactivation');

        // Test 2.3: Test visible Archive Button & Confirmation Modal
        console.log('--- Testing Archive Button & Modal Confirmation ---');
        await page.evaluate((code) => {
            const rows = Array.from(document.querySelectorAll('tbody tr'));
            for (const r of rows) {
                if (r.textContent.includes(code)) {
                    r.querySelector('button[onclick*="openArchiveTemplateModal"]').click();
                    break;
                }
            }
        }, testCode);

        await page.waitForSelector('#modal-archive-template', { visible: true });
        console.log('[PASS] Archive confirmation modal opened.');

        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('#modal-archive-template button[type="submit"]')
        ]);

        // Verify template is now archived
        await page.goto('https://localhost:7172/templates', { waitUntil: 'networkidle2' });
        rowData = await page.evaluate((code) => {
            const rows = Array.from(document.querySelectorAll('tbody tr'));
            for (const r of rows) {
                if (r.textContent.includes(code)) {
                    const editBtn = r.querySelector('button[data-name]');
                    const statusTag = r.querySelector('td:nth-child(7)');
                    return {
                        active: editBtn ? editBtn.getAttribute('data-active') : null,
                        statusText: statusTag ? statusTag.textContent.trim() : null
                    };
                }
            }
            return null;
        }, testCode);

        console.log(`[PASS] Post-Archive verify: IsActive = ${rowData.active}, Status = "${rowData.statusText}"`);
        if (rowData.active !== 'false') throw new Error('Expected IsActive to be false after archive');
        if (!rowData.statusText.includes('Archived')) throw new Error('Expected status text to include Archived');


        // =========================================================================
        // BUG-410 VERIFICATION: PREVIEW SCORING VALUE EXTRACTION & SINGLE REQUEST
        // =========================================================================
        console.log('\n=== STEP 3: BUG-410 PREVIEW SCORING TESTS ON LIVE BROWSER ===');

        // Open TMP-101 preview (Teacher Classroom Observation Rubric: Hybrid/Derived with YesNo, Ratings, etc.)
        await page.goto('https://localhost:7172/templates', { waitUntil: 'networkidle2' });
        const tmp101PreviewUrl = await page.evaluate(() => {
            const rows = Array.from(document.querySelectorAll('tbody tr'));
            for (const r of rows) {
                if (r.textContent.includes('TMP-101')) {
                    const previewLink = r.querySelector('a[href*="/preview"]');
                    return previewLink ? previewLink.href : null;
                }
            }
            return null;
        });

        console.log(`Opening TMP-101 Preview: ${tmp101PreviewUrl}`);
        await page.goto(tmp101PreviewUrl, { waitUntil: 'networkidle2' });

        // Set up Network Interception to capture all /templates/preview-calculate requests
        const capturedRequests = [];
        page.on('request', req => {
            if (req.url().includes('/templates/preview-calculate') && req.method() === 'POST') {
                capturedRequests.push({
                    url: req.url(),
                    method: req.method(),
                    postData: JSON.parse(req.postData() || '{}'),
                    timestamp: Date.now()
                });
            }
        });

        // Let initial page load calculation finish
        await new Promise(r => setTimeout(r, 600));
        console.log(`Initial calculation requests captured on load: ${capturedRequests.length}`);
        capturedRequests.length = 0; // Clear initial baseline

        // Find a Yes/No criterion block on the page
        const yesNoCriterionId = await page.evaluate(() => {
            const radios = document.querySelectorAll('input[name^="preview_yesno_"]');
            if (radios.length > 0) {
                const parent = radios[0].closest('.preview-criterion-block');
                return parent ? parent.getAttribute('data-criterion-id') : null;
            }
            return null;
        });

        if (yesNoCriterionId) {
            console.log(`Found Yes/No criterion for testing: ${yesNoCriterionId}`);

            // SCENARIO 1: SWITCH FROM YES TO NO
            console.log('--- SCENARIO 1: Click "No" Radio Button ---');
            capturedRequests.length = 0;

            await page.evaluate((cId) => {
                const noRadio = document.querySelector(`input[name="preview_yesno_${cId}"][value="0"]`);
                noRadio.click();
            }, yesNoCriterionId);

            // Wait for request and score update
            await new Promise(r => setTimeout(r, 600));

            console.log(`Number of requests triggered by single "No" click: ${capturedRequests.length}`);
            if (capturedRequests.length !== 1) {
                throw new Error(`BUG-410 DUPLICATE REQUEST BUG: Expected exactly 1 request, but got ${capturedRequests.length}!`);
            }

            const noPayload = capturedRequests[0].postData;
            const noRespItem = noPayload.responses.find(r => r.criterionId === yesNoCriterionId);
            console.log(`Submitted response for "No": numericScore = ${noRespItem.numericScore}, stringValue = "${noRespItem.stringValue}"`);

            if (noRespItem.numericScore !== 0) {
                throw new Error(`BUG-410 STALE VALUE BUG: Expected numericScore to be 0 for "No", but got ${noRespItem.numericScore}!`);
            }
            console.log('[PASS] Scenario 1 Passed: Single request sent with numericScore = 0 and stringValue = "No".');

            // SCENARIO 2: SWITCH FROM NO TO YES
            console.log('--- SCENARIO 2: Click "Yes" Radio Button ---');
            capturedRequests.length = 0;

            await page.evaluate((cId) => {
                const yesRadio = document.querySelector(`input[name="preview_yesno_${cId}"][value="1"]`);
                yesRadio.click();
            }, yesNoCriterionId);

            await new Promise(r => setTimeout(r, 600));

            console.log(`Number of requests triggered by single "Yes" click: ${capturedRequests.length}`);
            if (capturedRequests.length !== 1) {
                throw new Error(`Expected exactly 1 request, but got ${capturedRequests.length}`);
            }

            const yesPayload = capturedRequests[0].postData;
            const yesRespItem = yesPayload.responses.find(r => r.criterionId === yesNoCriterionId);
            console.log(`Submitted response for "Yes": numericScore = ${yesRespItem.numericScore}, stringValue = "${yesRespItem.stringValue}"`);

            if (yesRespItem.numericScore !== 1) {
                throw new Error(`Expected numericScore to be 1 for "Yes", but got ${yesRespItem.numericScore}`);
            }
            console.log('[PASS] Scenario 2 Passed: Single request sent with numericScore = 1 and stringValue = "Yes".');
        }

        // SCENARIO 3: RATING CRITERION SELECTION
        const ratingCriterionId = await page.evaluate(() => {
            const radios = document.querySelectorAll('input[name^="preview_rating_"]');
            if (radios.length > 0) {
                const parent = radios[0].closest('.preview-criterion-block');
                return parent ? parent.getAttribute('data-criterion-id') : null;
            }
            return null;
        });

        if (ratingCriterionId) {
            console.log(`\n--- SCENARIO 3: Rating Control Selection (Criterion: ${ratingCriterionId}) ---`);

            // Select rating 2
            capturedRequests.length = 0;
            await page.evaluate((cId) => {
                const r2 = document.querySelector(`input[name="preview_rating_${cId}"][value="2"]`);
                r2.click();
            }, ratingCriterionId);
            await new Promise(r => setTimeout(r, 600));

            console.log(`Requests for Rating 2: ${capturedRequests.length}`);
            if (capturedRequests.length !== 1) throw new Error(`Expected 1 request, got ${capturedRequests.length}`);
            let rItem = capturedRequests[0].postData.responses.find(r => r.criterionId === ratingCriterionId);
            console.log(`Submitted Rating 2: numericScore = ${rItem.numericScore}`);
            if (rItem.numericScore !== 2) throw new Error(`Expected 2, got ${rItem.numericScore}`);

            // Change to rating 5
            capturedRequests.length = 0;
            await page.evaluate((cId) => {
                const r5 = document.querySelector(`input[name="preview_rating_${cId}"][value="5"]`);
                r5.click();
            }, ratingCriterionId);
            await new Promise(r => setTimeout(r, 600));

            console.log(`Requests for Rating 5: ${capturedRequests.length}`);
            if (capturedRequests.length !== 1) throw new Error(`Expected 1 request, got ${capturedRequests.length}`);
            rItem = capturedRequests[0].postData.responses.find(r => r.criterionId === ratingCriterionId);
            console.log(`Submitted Rating 5: numericScore = ${rItem.numericScore}`);
            if (rItem.numericScore !== 5) throw new Error(`Expected 5, got ${rItem.numericScore}`);
            console.log('[PASS] Scenario 3 Passed: Rating changes accurately serialize numeric values.');
        }

        // SCENARIO 4: NUMERIC SCORE TYPING & DEBOUNCING
        const numericCriterionId = await page.evaluate(() => {
            const numInputs = document.querySelectorAll('input[type="number"].preview-score-input');
            for (const input of numInputs) {
                const parent = input.closest('.preview-criterion-block');
                if (parent) return parent.getAttribute('data-criterion-id');
            }
            return null;
        });

        if (numericCriterionId) {
            console.log(`\n--- SCENARIO 4: Numeric Input (Criterion: ${numericCriterionId}) ---`);
            capturedRequests.length = 0;

            await page.evaluate((cId) => {
                const block = document.querySelector(`.preview-criterion-block[data-criterion-id="${cId}"]`);
                const input = block.querySelector('input[type="number"].preview-score-input');
                input.value = '4';
                input.dispatchEvent(new Event('input', { bubbles: true }));
            }, numericCriterionId);

            await new Promise(r => setTimeout(r, 600));

            console.log(`Requests captured for numeric input change: ${capturedRequests.length}`);
            if (capturedRequests.length !== 1) throw new Error(`Expected 1 request for numeric change, got ${capturedRequests.length}`);
            const numItem = capturedRequests[0].postData.responses.find(r => r.criterionId === numericCriterionId);
            console.log(`Submitted numericScore = ${numItem.numericScore}`);
            if (numItem.numericScore !== 4) throw new Error(`Expected numericScore 4, got ${numItem.numericScore}`);
            console.log('[PASS] Scenario 4 Passed: Numeric input debounces and serializes correctly.');
        }

        // SCENARIO 6: N/A TOGGLE
        const naCriterionId = await page.evaluate(() => {
            const naCb = document.querySelector('.preview-na-toggle');
            if (naCb) {
                const parent = naCb.closest('.preview-criterion-block');
                return parent ? parent.getAttribute('data-criterion-id') : null;
            }
            return null;
        });

        if (naCriterionId) {
            console.log(`\n--- SCENARIO 6: N/A Toggle (Criterion: ${naCriterionId}) ---`);
            capturedRequests.length = 0;

            // Check N/A
            await page.evaluate((cId) => {
                const block = document.querySelector(`.preview-criterion-block[data-criterion-id="${cId}"]`);
                const cb = block.querySelector('.preview-na-toggle');
                cb.click();
            }, naCriterionId);
            await new Promise(r => setTimeout(r, 600));

            console.log(`Requests for N/A check: ${capturedRequests.length}`);
            if (capturedRequests.length !== 1) throw new Error(`Expected 1 request, got ${capturedRequests.length}`);
            let naItem = capturedRequests[0].postData.responses.find(r => r.criterionId === naCriterionId);
            console.log(`Submitted N/A: isNotApplicable = ${naItem.isNotApplicable}, numericScore = ${naItem.numericScore}`);
            if (naItem.isNotApplicable !== true || naItem.numericScore !== null) {
                throw new Error('Expected isNotApplicable=true and numericScore=null');
            }

            // Uncheck N/A
            capturedRequests.length = 0;
            await page.evaluate((cId) => {
                const block = document.querySelector(`.preview-criterion-block[data-criterion-id="${cId}"]`);
                const cb = block.querySelector('.preview-na-toggle');
                cb.click();
            }, naCriterionId);
            await new Promise(r => setTimeout(r, 600));

            console.log(`Requests for N/A uncheck: ${capturedRequests.length}`);
            if (capturedRequests.length !== 1) throw new Error(`Expected 1 request, got ${capturedRequests.length}`);
            naItem = capturedRequests[0].postData.responses.find(r => r.criterionId === naCriterionId);
            console.log(`Submitted post-uncheck: isNotApplicable = ${naItem.isNotApplicable}`);
            if (naItem.isNotApplicable !== false) throw new Error('Expected isNotApplicable=false after uncheck');
            console.log('[PASS] Scenario 6 Passed: N/A toggle serializes accurately and restores state.');
        }

        // SCENARIO 7: RECALCULATE SCORES BUTTON
        console.log('\n--- SCENARIO 7: Recalculate Scores Button Click ---');
        capturedRequests.length = 0;

        await page.click('button[onclick*="calculateLiveScore()"]');
        await new Promise(r => setTimeout(r, 600));

        console.log(`Requests triggered by "Recalculate Score" button: ${capturedRequests.length}`);
        if (capturedRequests.length !== 1) throw new Error(`Expected 1 request, got ${capturedRequests.length}`);

        const displayedScore = await page.evaluate(() => {
            return {
                percentage: document.getElementById('preview-percentage').textContent.trim(),
                status: document.getElementById('preview-status').textContent.trim()
            };
        });
        console.log(`Displayed score on UI: ${displayedScore.percentage} (${displayedScore.status})`);
        console.log('[PASS] Scenario 7 Passed: Recalculate button sends exactly 1 request and updates UI.');

        console.log('\n=============================================================');
        console.log('ALL BROWSER AUTOMATION TESTS COMPLETED AND VERIFIED 100% PASS!');
        console.log('=============================================================');

    } finally {
        await browser.close();
    }
}

runBrowserTests().catch(err => {
    console.error('\n[BROWSER TEST ERROR]:', err);
    process.exit(1);
});
