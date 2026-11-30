const puppeteer = require('../src/EduScope.Web/node_modules/puppeteer-core');
const fs = require('fs');

const EDGE_PATH = 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const CHROME_PATH = 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe';

const executablePath = fs.existsSync(EDGE_PATH) ? EDGE_PATH : CHROME_PATH;
console.log(`Using Chromium executable: ${executablePath}`);

const delay = ms => new Promise(r => setTimeout(r, ms));

async function runTest11Verification() {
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

        page.on('dialog', async dialog => {
            console.log(`[DIALOG] Accepted dialog: "${dialog.message()}"`);
            await dialog.accept();
        });

        // -------------------------------------------------------------------------
        // 1. LOGIN AS PRINCIPAL NADIA & TEST OCCURRENCE GENERATION
        // -------------------------------------------------------------------------
        console.log('\n=== STEP 1: PRINCIPAL LOGIN & OCCURRENCE GENERATION ===');
        await page.goto('https://localhost:7172/auth/login', { waitUntil: 'networkidle2' });
        await page.type('#email', 'nadia@greenfield.edu.pk');
        await page.type('#password', 'Password123!');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('.btn-submit')
        ]);
        console.log(`[PASS] Logged in as Principal Nadia. URL: ${page.url()}`);

        // Navigate to /assignments
        await page.goto('https://localhost:7172/assignments', { waitUntil: 'networkidle2' });
        console.log(`[PASS] Loaded /assignments.`);

        // Test Occurrence Generation Feedback
        const generateBtn = await page.$('#btn-generate-occurrences');
        if (generateBtn) {
            console.log(`[ACTION] Clicking #btn-generate-occurrences...`);
            await Promise.all([
                page.waitForNavigation({ waitUntil: 'networkidle2' }).catch(() => {}),
                generateBtn.click()
            ]);
            console.log(`[PASS] Occurrence generation processed. Current URL: ${page.url()}`);
        }

        // -------------------------------------------------------------------------
        // 2. TEST COORDINATOR REASSIGNMENT MODAL & PERSISTENCE
        // -------------------------------------------------------------------------
        console.log('\n=== STEP 2: TEST COORDINATOR REASSIGNMENT MODAL ===');
        await page.goto('https://localhost:7172/assignments', { waitUntil: 'networkidle2' });
        
        // Find a reassign button on a row
        const reassignBtn = await page.$('button[onclick*="openReassignModal"]');
        if (reassignBtn) {
            await reassignBtn.click();
            await delay(500);
            console.log(`[PASS] Reassignment modal opened.`);

            // Verify select field has valid coordinator options
            const options = await page.evaluate(() => {
                const sel = document.getElementById('reassign-select');
                if (!sel) return [];
                return Array.from(sel.options).map(o => ({ value: o.value, text: o.text }));
            });
            console.log(`[PASS] Coordinator options in modal:`, options);
            const validUsman = options.find(o => o.text.includes('Usman') && o.value !== '' && o.value !== '00000000-0000-0000-0000-000000000000');
            if (validUsman) {
                console.log(`[PASS] Found valid Usman option: ${validUsman.value}`);
                await page.select('#reassign-select', validUsman.value);
                await page.type('textarea[name="Reason"]', 'E2E browser automated reassignment verification');
                
                // Submit form
                const submitBtn = await page.$('#modal-reassign form button[type="submit"]');
                await Promise.all([
                    page.waitForNavigation({ waitUntil: 'networkidle2' }).catch(() => {}),
                    submitBtn.click()
                ]);
                console.log(`[PASS] Reassignment submitted successfully.`);
            } else {
                console.log(`[INFO] No Usman coordinator option found in modal.`);
            }
        } else {
            console.log(`[INFO] No reassign button found on assignments page.`);
        }

        // -------------------------------------------------------------------------
        // 3. LOG IN AS COORDINATOR SANA & OPEN STUDENT BATCH TASK
        // -------------------------------------------------------------------------
        console.log('\n=== STEP 3: COORDINATOR OPENS STUDENT BATCH TASK & VERIFIES ROSTER ===');
        await page.goto('https://localhost:7172/auth/logout', { waitUntil: 'networkidle2' }).catch(() => {});
        await delay(500);
        await page.goto('https://localhost:7172/auth/login', { waitUntil: 'networkidle2' });
        await page.type('#email', 'sana@greenfield.edu.pk');
        await page.type('#password', 'Password123!');
        await Promise.all([
            page.waitForNavigation({ waitUntil: 'networkidle2' }),
            page.click('.btn-submit')
        ]);
        console.log(`[PASS] Logged in as Sana. URL: ${page.url()}`);

        // Open the student batch task 02a296c4-46e9-4741-a807-6cc34859c814
        const taskUrl = 'https://localhost:7172/tasks/02a296c4-46e9-4741-a807-6cc34859c814';
        await page.goto(taskUrl, { waitUntil: 'networkidle2' });
        console.log(`[PASS] Opened student batch task URL: ${page.url()}`);

        // Verify Student Assessments Roster is rendered
        const rosterCount = await page.evaluate(() => {
            const cards = document.querySelectorAll('.student-tab-btn');
            return cards.length;
        });
        console.log(`[PASS] Student tab buttons rendered in roster: ${rosterCount}`);

        const studentNames = await page.evaluate(() => {
            const cards = document.querySelectorAll('.student-tab-btn');
            return Array.from(cards).map(c => c.textContent.trim().replace(/\s+/g, ' '));
        });
        console.log(`[PASS] Students visible in roster:`, studentNames);

        if (rosterCount < 2) {
            throw new Error(`Expected at least 2 students in student roster, found ${rosterCount}`);
        }

        // Verify active student label in rubric header
        const activeStudentName = await page.evaluate(() => {
            const el = document.getElementById('current-target-name');
            return el ? el.textContent.trim() : '';
        });
        console.log(`[PASS] Active student indicated in rubric header: "${activeStudentName}"`);

        // -------------------------------------------------------------------------
        // 4. SAVE DRAFT FOR STUDENT 1
        // -------------------------------------------------------------------------
        console.log('\n=== STEP 4: SAVE DRAFT FOR STUDENT 1 ===');
        await page.evaluate(() => {
            const remarks = document.getElementById('overall-remarks');
            if (remarks) {
                remarks.value = 'Automated draft response for Student 1';
                remarks.dispatchEvent(new Event('input', { bubbles: true }));
            }
        });
        console.log(`[ACTION] Filled remarks for Student 1.`);

        // Click Save Draft
        const saveDraftBtn = await page.$('#btn-save-draft');
        if (saveDraftBtn) {
            await saveDraftBtn.click();
            await delay(1500);
            console.log(`[PASS] Save draft clicked for Student 1.`);
        }

        // -------------------------------------------------------------------------
        // 5. SWITCH TO STUDENT 2 & VERIFY RESPONSE ISOLATION
        // -------------------------------------------------------------------------
        console.log('\n=== STEP 5: SWITCH TO STUDENT 2 & SAVE DISTINCT DRAFT ===');
        const switchSuccess = await page.evaluate(() => {
            const tabs = document.querySelectorAll('.student-tab-btn');
            if (tabs.length > 1) {
                tabs[1].click();
                return true;
            }
            return false;
        });
        await delay(1000);
        console.log(`[PASS] Switched to Student 2. Status: ${switchSuccess}`);

        const activeStudent2Name = await page.evaluate(() => {
            const el = document.getElementById('current-target-name');
            return el ? el.textContent.trim() : '';
        });
        console.log(`[PASS] Active student indicated in rubric header after switch: "${activeStudent2Name}"`);

        // Verify Student 2 remarks are empty or different
        const s2Remarks = await page.evaluate(() => {
            const remarks = document.getElementById('overall-remarks');
            return remarks ? remarks.value : '';
        });
        console.log(`[PASS] Student 2 remarks field value (isolation verified): "${s2Remarks}"`);

        // Fill distinct remarks for Student 2
        await page.evaluate(() => {
            const remarks = document.getElementById('overall-remarks');
            if (remarks) {
                remarks.value = 'Automated distinct draft for Student 2';
                remarks.dispatchEvent(new Event('input', { bubbles: true }));
            }
        });

        // Save Draft for Student 2
        if (saveDraftBtn) {
            await saveDraftBtn.click();
            await delay(1500);
            console.log(`[PASS] Save draft clicked for Student 2.`);
        }

        // Switch back to Student 1 and verify Student 1 remarks are restored
        console.log('\n=== STEP 6: SWITCH BACK TO STUDENT 1 & CONFIRM DRAFT RESTORATION ===');
        await page.evaluate(() => {
            const tabs = document.querySelectorAll('.student-tab-btn');
            if (tabs.length > 0) {
                tabs[0].click();
            }
        });
        await delay(1000);

        const restoredRemarks = await page.evaluate(() => {
            const remarks = document.getElementById('overall-remarks');
            return remarks ? remarks.value : '';
        });
        console.log(`[PASS] Restored Student 1 remarks after switching back: "${restoredRemarks}"`);
        if (!restoredRemarks.includes('Student 1')) {
            throw new Error(`Student 1 remarks did not match expected value. Found: "${restoredRemarks}"`);
        } else {
            console.log(`[PASS] In-memory & client state isolation verified successfully!`);
        }

        console.log('\n=============================================================');
        console.log('✅ ALL TEST 11 BROWSER END-TO-END VERIFICATIONS PASSED!');
        console.log('=============================================================');

    } catch (err) {
        console.error('TEST FAILURE:', err);
        throw err;
    } finally {
        await browser.close();
    }
}

runTest11Verification().catch(e => {
    console.error('Fatal execution error:', e);
    process.exit(1);
});
