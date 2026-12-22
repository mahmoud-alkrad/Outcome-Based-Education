
// The assistant endpoints send { error } in the interface language. Other failures (403, antiforgery 400) have no body.
function assistantErrorText(response, data) {
    if (data && typeof data.error === "string") return data.error;
    if (response.status === 403) {
        return uiText("You do not have permission to use the assistant.", "ليس لديك صلاحية لاستخدام المساعد.");
    }
    if (response.status === 400) {
        return uiText("The request was rejected. Please reload the page and try again.",
            "رُفض الطلب. يرجى إعادة تحميل الصفحة ثم المحاولة مرة أخرى.");
    }
    return uiText("The assistant could not answer. Please try again.",
        "تعذّرت الإجابة. يرجى المحاولة مرة أخرى.");
}

document.addEventListener("DOMContentLoaded", function () {
    const assistant = document.getElementById("aiAssistant");

    if (!assistant) return;

    const toggleButton = document.getElementById("aiAssistantToggle");
    const closeButton = document.getElementById("aiAssistantClose");
    const panel = document.getElementById("aiAssistantPanel");
    const messages = document.getElementById("aiAssistantMessages");
    const form = document.getElementById("aiAssistantForm");
    const input = document.getElementById("aiAssistantInput");
    const sendButton = document.getElementById("aiAssistantSend");
    let sending = false;

    function openAssistant() {
        panel.hidden = false;
        toggleButton.setAttribute("aria-expanded", "true");
        input.focus();
    }

    function closeAssistant() {
        panel.hidden = true;
        toggleButton.setAttribute("aria-expanded", "false");
        toggleButton.focus();
    }

    toggleButton.addEventListener("click", function () {
        if (panel.hidden) {
            openAssistant();
        } else {
            closeAssistant();
        }
    });

    closeButton.addEventListener("click", closeAssistant);

    document.addEventListener("keydown", function (event) {
        if (event.key === "Escape" && !panel.hidden) {
            closeAssistant();
        }
    });

    // Text is written with textContent only, so a question or a reply is never parsed as HTML.
    // type: "user", "reply", "pending" or "error".
    function addMessage(type, text) {
        const bubble = document.createElement("div");
        bubble.className = "ai-assistant__message ai-assistant__message--" + type;
        bubble.dir = "auto";
        bubble.textContent = text;
        messages.appendChild(bubble);
        messages.scrollTop = messages.scrollHeight;
        return bubble;
    }

    async function sendQuestion(question) {
        const formData = new FormData();
        formData.append("message", question);

        // postForm, uiText and handleSessionExpired come from site.js; postForm adds the antiforgery header.
        const response = await postForm(assistant.dataset.askUrl, formData);
        if (response.status === 401) {
            await handleSessionExpired(uiText("Your session has expired. Please log in again.",
                "انتهت الجلسة، يرجى تسجيل الدخول مرة أخرى."));
            return;
        }

        let data = null;
        try { data = await response.json(); } catch (e) { }

        if (!response.ok || !data || typeof data.reply !== "string") {
            addMessage("error", assistantErrorText(response, data));
            return;
        }
        addMessage("reply", data.reply);
        if (data.truncated) {
            addMessage("error", uiText("The answer was cut off because it was too long.",
                "لم تكتمل الإجابة لأنها طويلة."));
        }
    }

    form.addEventListener("submit", async function (event) {
        event.preventDefault();
        const question = input.value.trim();
        if (sending || !question) return;

        sending = true;
        sendButton.disabled = true;
        addMessage("user", question);
        input.value = "";
        const pending = addMessage("pending", uiText("Preparing the answer…", "جارٍ إعداد الإجابة…"));

        try {
            await sendQuestion(question);
        } catch (e) {
            addMessage("error", uiText("Connection failed. Check your network and try again.",
                "تعذر الاتصال. تحقق من الشبكة وحاول مرة أخرى."));
        } finally {
            pending.remove();
            sending = false;
            sendButton.disabled = false;
            if (!panel.hidden) input.focus();
        }
    });

    // Disabled in the HTML, so the form cannot be submitted as a normal page request without this script.
    input.disabled = false;
    sendButton.disabled = false;
});

// CLO assistant (instructors only; the dialog is not rendered for other roles). AI suggestions are drafts: they stay in
// this page until the instructor accepts them and confirms the save, which uses the normal CourseGoal endpoints.
document.addEventListener("DOMContentLoaded", function () {
    const dialog = document.getElementById("cloAssistant");
    const openButton = document.getElementById("cloAssistantOpen");
    if (!dialog || !openButton) return;

    const byId = id => document.getElementById(id);
    const courseSelect = byId("cloAiCourse");
    const cloSelect = byId("cloAiClo");
    const description = byId("cloAiDescription");
    const details = byId("cloAiDetails");
    const status = byId("cloAiStatus");
    const results = byId("cloAiResults");
    const runButton = byId("cloAiRun");
    const saveButton = byId("cloAiSave");
    const confirmButton = byId("cloAiConfirm");
    const backButton = byId("cloAiBack");
    const urls = dialog.dataset;
    const maxLength = Number(urls.maxLength);
    const maxAvoid = 20;

    const categories = [
        ["Knowledge", uiText("Knowledge", "المعرفة")],
        ["Skills", uiText("Skills", "المهارات")],
        ["Competencies", uiText("Competencies", "الكفايات")]
    ];
    const levelNames = {
        Remember: uiText("Remember", "التذكّر"), Understand: uiText("Understand", "الفهم"),
        Apply: uiText("Apply", "التطبيق"), Analyze: uiText("Analyze", "التحليل"),
        Evaluate: uiText("Evaluate", "التقويم"), Create: uiText("Create", "الإبداع")
    };

    let courses = [];
    let vagueVerbs = [];
    let mode = "generate";
    // Suggestions of the current course. state: "new", "accepted", "rejected" or "saved".
    let items = [];
    let review = null;          // { clo, comments, item }
    let selectedCourse = "";
    let busy = false;
    let savedAny = false;
    let nextId = 1;
    let request = null;         // AbortController of the running AI request

    function make(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined) node.textContent = text;   // text only, never HTML
        return node;
    }

    function currentCourse() { return courses.find(c => String(c.id) === courseSelect.value); }
    function activeItems() { return mode === "generate" ? items : (review ? [review.item] : []); }
    function accepted() { return activeItems().filter(i => i.state === "accepted"); }
    function hasWork() {
        return items.some(i => i.state === "accepted" || (i.edited && i.state === "new"))
            || (review !== null && review.item.state !== "saved");
    }

    // ---- requests
    async function readJson(response) {
        try { return await response.json(); } catch (e) { return null; }
    }

    // Returns the data, or null after showing the error.
    async function askAssistant(url, formData) {
        request = new AbortController();
        const own = request;
        setBusy(true);
        try {
            const response = await fetch(url, {
                method: "POST",
                headers: { "RequestVerificationToken": getAntiForgeryToken() },
                body: formData,
                signal: own.signal
            });
            if (response.status === 401) { await handleSessionExpired(); return null; }
            const data = await readJson(response);
            if (own.signal.aborted) return null;
            if (!response.ok || !data) {
                OBE.form.alert(dialog, response.status === 403
                    ? uiText("This course is not assigned to you.", "هذا المقرر غير معيّن لك.")
                    : assistantErrorText(response, data));
                return null;
            }
            return data;
        } catch (e) {
            if (!own.signal.aborted) showConnectionFailed(dialog);
            return null;
        } finally {
            if (request === own) { request = null; setBusy(false); }
        }
    }

    async function loadCourses() {
        courseSelect.replaceChildren(new Option(uiText("Loading…", "جارٍ التحميل…"), ""));
        courseSelect.disabled = true;
        runButton.disabled = true;
        try {
            const response = await fetch(urls.coursesUrl, { headers: { "Accept": "application/json" } });
            // An expired session answers a GET with a redirect to the login page.
            if (response.status === 401 || response.redirected) { await handleSessionExpired(); return; }
            const data = response.ok ? await readJson(response) : null;
            if (!data) {
                courseSelect.replaceChildren(new Option("—", ""));
                OBE.form.alert(dialog, assistantErrorText(response, null));
                return;
            }
            courses = data.courses;
            vagueVerbs = data.vagueVerbs;
        } catch (e) {
            courseSelect.replaceChildren(new Option("—", ""));
            showConnectionFailed(dialog);
            return;
        }
        if (!courses.length) {
            courseSelect.replaceChildren(new Option(uiText("No courses are assigned to you", "لا توجد مقررات معيّنة لك"), ""));
            return;
        }
        courseSelect.replaceChildren(new Option(uiText("Select a course", "اختر مقررًا"), ""),
            ...courses.map(c => new Option((c.code ?? "") + " — " + localName(c.nameEn, c.nameAr), c.id)));
        courseSelect.disabled = false;
        runButton.disabled = false;
        if (courses.length === 1) courseSelect.value = courses[0].id;
        selectedCourse = courseSelect.value;
        fillClos();
    }

    function fillClos() {
        const clos = currentCourse()?.clos ?? [];
        cloSelect.replaceChildren(
            new Option(clos.length || !courseSelect.value
                ? uiText("Select a CLO", "اختر مخرجًا") : uiText("This course has no CLOs yet", "لا توجد مخرجات لهذا المقرر بعد"), ""),
            ...clos.map(c => {
                const text = localName(c.descriptionEn, c.descriptionAr);
                return new Option((c.code ?? "") + " — " + (text.length > 90 ? text.slice(0, 90) + "…" : text), c.id);
            }));
    }

    // ---- view state
    function setBusy(value) {
        busy = value;
        dialog.querySelectorAll('[data-clo-view="edit"] input, [data-clo-view="edit"] select, [data-clo-view="edit"] textarea, [data-clo-view="edit"] button')
            .forEach(control => { if (control !== runButton) control.disabled = value; });
        dialog.setAttribute("aria-busy", String(value));
        const label = uiText("Generating… this can take up to a minute", "جارٍ الإنشاء… قد يستغرق ذلك حتى دقيقة");
        if (value) OBE.ui.setBusy(runButton, true, uiText("Generating…", "جارٍ الإنشاء…"));
        else OBE.ui.setBusy(runButton, false);
        status.textContent = value ? label : "";
        if (!value) updateButtons();
    }

    function updateButtons() {
        if (busy) return;
        runButton.textContent = mode === "review"
            ? (review ? uiText("Review again", "مراجعة مرة أخرى") : uiText("Review CLO", "مراجعة المخرج"))
            : (items.length ? uiText("Regenerate", "إعادة الإنشاء") : uiText("Generate CLOs", "إنشاء المخرجات"));
        const count = accepted().length;
        saveButton.disabled = count === 0;
        saveButton.textContent = mode === "review"
            ? uiText("Update CLO…", "تحديث المخرج…")
            : uiText("Save accepted (" + count + ")…", "حفظ المقبول (" + count + ")…");
    }

    function showView(name) {
        dialog.querySelectorAll("[data-clo-view]").forEach(v => { v.hidden = v.dataset.cloView !== name; });
        if (name === "confirm") byId("cloAiConfirmTitle").focus();
    }

    function setMode(value) {
        mode = value;
        dialog.querySelectorAll("[data-clo-mode]").forEach(b => b.setAttribute("aria-pressed", String(b.dataset.cloMode === mode)));
        dialog.querySelectorAll("[data-clo-for]").forEach(f => { f.hidden = f.dataset.cloFor !== mode; });
        OBE.form.clear(dialog);
        status.textContent = "";
        render();
    }

    // ---- suggestions
    function newItem(suggestion, code) {
        return {
            id: nextId++, category: suggestion.category, level: suggestion.bloomLevel,
            en: suggestion.descriptionEn, ar: suggestion.descriptionAr,
            code, state: "new", edited: false, error: ""
        };
    }

    function usedCodes() {
        return new Set([...(currentCourse()?.clos ?? []).map(c => c.code), ...items.filter(i => i.state !== "rejected").map(i => i.code)]
            .map(c => (c ?? "").trim().toUpperCase()));
    }

    function nextCode() {
        const used = usedCodes();
        let n = 1;
        while (used.has("CLO" + n)) n++;
        return "CLO" + n;
    }

    // The first word that cannot be measured, or "". The shadda is kept: يعرّف (define) is measurable, يعرف (know) is not.
    function vagueVerb(text) {
        const first = text.trim().toLowerCase()
            .replace(/^(the\s+)?students?\s+(will|should)\s+(be\s+able\s+to\s+)?/, "")
            .replace(/^(أن\s+)/, "").split(/[\s،,.]+/)[0].replace(/[\u064B-\u0650\u0652]/g, "");
        return vagueVerbs.includes(first) ? first : "";
    }

    function problem(item) {
        if (!item.en.trim() || !item.ar.trim()) return uiText("Both descriptions are required.", "الوصفان مطلوبان.");
        if (mode === "review") return "";
        const code = item.code.trim().toUpperCase();
        if (!code) return uiText("A code is required.", "الرمز مطلوب.");
        const taken = (currentCourse()?.clos ?? []).some(c => (c.code ?? "").trim().toUpperCase() === code)
            || accepted().some(i => i !== item && i.code.trim().toUpperCase() === code);
        return taken ? uiText("This code is already used in the course.", "هذا الرمز مستخدم في المقرر.") : "";
    }

    function badges(item) {
        const row = make("div", "clo-ai__badges");
        row.append(badge(categories.find(c => c[0] === item.category)[1], "brand"),
            badge(uiText("Bloom: ", "بلوم: ") + levelNames[item.level], "neutral"));
        if (item.state === "accepted") row.append(badge(uiText("Accepted", "مقبول"), "success"));
        if (item.state === "saved") row.append(badge(uiText("Saved", "محفوظ"), "success"));
        return row;
    }

    function textField(item, key, label, lang) {
        const field = make("div", "ui-field");
        const id = "cloAiItem" + item.id + key;
        const caption = make("label", "ui-label", label);
        caption.htmlFor = id;
        const area = make("textarea", "ui-textarea");
        area.id = id;
        area.lang = lang;
        area.dir = lang === "ar" ? "rtl" : "ltr";
        area.rows = 2;
        area.maxLength = maxLength;
        area.value = item[key];
        area.readOnly = item.state === "saved";
        const warning = make("p", "ui-hint clo-ai__warning");
        const check = () => {
            const verb = vagueVerb(area.value);
            warning.hidden = !verb;
            warning.textContent = verb ? uiText('"' + verb + '" is hard to measure. Use a verb such as explain, apply or design.',
                "الفعل «" + verb + "» يصعب قياسه. استخدم فعلًا مثل يشرح أو يطبّق أو يصمّم.") : "";
        };
        area.addEventListener("input", () => { item[key] = area.value; item.edited = true; check(); });
        check();
        field.append(caption, area, warning);
        return field;
    }

    function card(item) {
        const box = make("article", "clo-ai__item clo-ai__item--" + item.state);
        const top = make("div", "clo-ai__item-top");
        top.append(badges(item));
        const actions = make("div", "clo-ai__actions");
        const action = (text, icon, state, className) => {
            const button = make("button", "ui-btn ui-btn--sm " + className);
            button.type = "button";
            button.append(obeIcon(icon), make("span", "", text));
            button.addEventListener("click", () => {
                item.state = state;
                item.error = "";
                dialog.dataset.uiDirty = String(hasWork());
                render();
                byId("cloAiCard" + item.id)?.querySelector("button")?.focus();
            });
            actions.append(button);
        };
        if (item.state === "new") action(uiText("Accept", "قبول"), "check", "accepted", "ui-btn--secondary");
        if (item.state === "new") action(uiText("Reject", "رفض"), "x", "rejected", "ui-btn--ghost");
        if (item.state === "accepted") action(uiText("Undo accept", "التراجع عن القبول"), "x", "new", "ui-btn--ghost");
        if (item.state === "rejected") action(uiText("Restore", "استعادة"), "plus", "new", "ui-btn--ghost");
        top.append(actions);
        box.id = "cloAiCard" + item.id;
        box.append(top);

        if (item.state === "rejected") {
            const text = make("p", "clo-ai__rejected", localName(item.en, item.ar));
            text.dir = "auto";
            box.append(text);
            return box;
        }
        if (mode === "generate") {
            const field = make("div", "ui-field clo-ai__code");
            const caption = make("label", "ui-label", uiText("CLO code", "رمز المخرج"));
            const input = make("input", "ui-input");
            input.id = "cloAiItem" + item.id + "code";
            caption.htmlFor = input.id;
            input.dir = "ltr";
            input.maxLength = 50;
            input.value = item.code;
            input.readOnly = item.state === "saved";
            input.addEventListener("input", () => { item.code = input.value; item.edited = true; });
            field.append(caption, input);
            box.append(field);
        }
        box.append(textField(item, "en", uiText("Description (English)", "الوصف (بالإنجليزية)"), "en"),
            textField(item, "ar", uiText("Description (Arabic)", "الوصف (بالعربية)"), "ar"));
        if (item.error) {
            const error = make("p", "ui-error", item.error);
            error.setAttribute("role", "alert");
            box.append(error);
        }
        return box;
    }

    function oldText(clo) {
        const box = make("div", "clo-ai__item");
        box.append(make("p", "ui-label", uiText("Current text: ", "النص الحالي: ") + (clo.code ?? "")));
        [["en", "ltr", clo.descriptionEn], ["ar", "rtl", clo.descriptionAr]].forEach(([lang, dir, text]) => {
            const p = make("p", "", text ?? "");
            p.lang = lang;
            p.dir = dir;
            box.append(p);
        });
        return box;
    }

    function render() {
        results.replaceChildren();
        if (mode === "generate") {
            categories.forEach(([key, name]) => {
                const group = items.filter(i => i.category === key);
                if (!group.length) return;
                const section = make("section", "clo-ai__group");
                section.append(make("h3", "clo-ai__heading", name), ...group.map(card));
                results.append(section);
            });
        } else if (review) {
            if (review.comments.length) {
                const list = make("ul", "clo-ai__comments");
                review.comments.forEach(c => {
                    const li = make("li", "", c);
                    li.dir = "auto";
                    list.append(li);
                });
                results.append(make("h3", "clo-ai__heading", uiText("Review comments", "ملاحظات المراجعة")), list);
            }
            results.append(oldText(review.clo),
                make("h3", "clo-ai__heading", uiText("Suggested text", "النص المقترح")), card(review.item));
        }
        updateButtons();
    }

    // ---- generate / review
    async function run() {
        if (busy) return;
        OBE.form.clear(dialog);
        const required = uiText("This field is required.", "هذا الحقل مطلوب.");
        const needed = mode === "generate" ? [courseSelect, description] : [courseSelect, cloSelect];
        let valid = needed.map(f => OBE.form.required(f, required)).every(Boolean);
        const formData = new FormData();
        formData.append("Description", description.value.trim());

        if (mode === "review") {
            if (!valid) { OBE.form.focusFirstInvalid(dialog); return; }
            const clo = currentCourse().clos.find(c => String(c.id) === cloSelect.value);
            formData.append("CourseGoalId", clo.id);
            const data = await askAssistant(urls.reviewUrl, formData);
            if (!data) return;
            review = { clo, comments: data.comments, item: newItem(data.suggestion, clo.code ?? "") };
        } else {
            const levels = [...dialog.querySelectorAll('input[name="cloAiLevel"]:checked')].map(l => l.value);
            if (!levels.length) {
                const error = byId("cloAiLevels-error");
                error.textContent = uiText("Choose at least one level.", "اختر مستوى واحدًا على الأقل.");
                error.hidden = false;
                valid = false;
            }
            if (!valid) { OBE.form.focusFirstInvalid(dialog); return; }
            formData.append("CourseId", courseSelect.value);
            formData.append("Details", details.value.trim());
            levels.forEach(l => formData.append("Levels", l));
            // Everything shown so far, so that regenerating does not return the same outcomes.
            items.filter(i => i.state !== "saved" && i.en.trim()).slice(-maxAvoid)
                .forEach(i => formData.append("Avoid", i.en.trim().slice(0, maxLength)));
            const data = await askAssistant(urls.suggestUrl, formData);
            if (!data) return;
            // Accepted, edited and saved suggestions stay; the others are replaced.
            items = items.filter(i => i.state === "accepted" || i.state === "saved" || (i.edited && i.state === "new"));
            data.suggestions.forEach(s => items.push(newItem(s, nextCode())));
        }
        dialog.dataset.uiDirty = "true";
        render();
        status.textContent = uiText("The suggestions are ready. Review them before you accept any.",
            "الاقتراحات جاهزة. راجعها قبل قبول أي منها.");
        results.scrollIntoView({ block: "start" });
    }

    // ---- confirm and save
    function openConfirm() {
        const list = accepted();
        let firstBad = null;
        list.forEach(item => { item.error = problem(item); if (item.error && !firstBad) firstBad = item; });
        render();
        if (firstBad) { byId("cloAiCard" + firstBad.id).scrollIntoView({ block: "center" }); return; }
        const course = currentCourse();
        const name = (course.code ?? "") + " — " + localName(course.nameEn, course.nameAr);
        byId("cloAiConfirmTitle").textContent = mode === "review"
            ? uiText("Update this CLO of " + name + "?", "تحديث هذا المخرج في " + name + "؟")
            : uiText("Add " + list.length + " " + enPlural(list.length, "CLO", "CLOs") + " to " + name + "?",
                "إضافة المخرجات التالية (" + list.length + ") إلى " + name + "؟");
        const rows = list.map(item => {
            const box = make("div", "clo-ai__item");
            const code = make("span", "ui-code", item.code.trim());
            const en = make("p", "", item.en.trim());
            en.lang = "en";
            en.dir = "ltr";
            const ar = make("p", "", item.ar.trim());
            ar.lang = "ar";
            ar.dir = "rtl";
            box.append(code, en, ar);
            return box;
        });
        byId("cloAiConfirmList").replaceChildren(...(mode === "review"
            ? [oldText(review.clo), make("h3", "clo-ai__heading", uiText("New text", "النص الجديد")), ...rows] : rows));
        showView("confirm");
    }

    async function save() {
        const course = currentCourse();
        const updating = mode === "review";
        const target = review?.clo;
        const list = accepted();
        let saved = 0;
        status.textContent = "";
        OBE.ui.setBusy(confirmButton, true, uiText("Saving…", "جارٍ الحفظ…"));
        backButton.disabled = true;
        for (const item of list) {
            const formData = new FormData();
            formData.append("Id", updating ? target.id : 0);
            formData.append("CourseId", course.id);
            formData.append("Code", updating ? (target.code ?? "") : item.code.trim());
            formData.append("DescriptionEn", item.en.trim());
            formData.append("DescriptionAr", item.ar.trim());
            try {
                const response = await postForm(updating ? urls.updateUrl : urls.createUrl, formData);
                if (!response.ok) {
                    const failure = await getRequestErrorMessage(response);
                    if (failure.sessionExpired) { await handleSessionExpired(failure.message); return; }
                    item.error = failure.message;
                    continue;
                }
                const record = await readJson(response);
                item.state = "saved";
                item.error = "";
                saved++;
                savedAny = true;
                if (updating) {
                    target.descriptionEn = item.en.trim();
                    target.descriptionAr = item.ar.trim();
                } else {
                    course.clos.push({ id: record?.id, code: item.code.trim(), descriptionEn: item.en.trim(), descriptionAr: item.ar.trim() });
                }
            } catch (e) {
                item.error = uiText("Connection failed. Check the CLO list before you try again.",
                    "تعذر الاتصال. راجع قائمة المخرجات قبل إعادة المحاولة.");
            }
        }
        OBE.ui.setBusy(confirmButton, false);
        backButton.disabled = false;
        const failed = list.length - saved;
        if (saved) {
            OBE.ui.toast({ type: "success", title: updating ? uiText("CLO updated", "تم تحديث المخرج")
                : uiText(saved + " " + enPlural(saved, "CLO", "CLOs") + " saved", "تم حفظ المخرجات (" + saved + ")") });
        }
        if (!dialog.open) { reloadList(); return; }
        const selected = cloSelect.value;
        fillClos();
        cloSelect.value = selected;
        showView("edit");
        render();
        dialog.dataset.uiDirty = String(hasWork());
        if (failed) {
            OBE.form.alert(dialog, uiText(failed + " could not be saved. The reason is shown on each one.",
                "تعذر حفظ " + failed + ". السبب موضح عند كل مخرج."));
        }
    }

    // The CLO page was rendered before the save.
    function reloadList() {
        if (savedAny && byId("closTable")) window.location.reload();
    }

    // ---- events
    openButton.addEventListener("click", function () {
        byId("aiAssistantClose").click();   // closes the chat and gives the focus back to its button
        reset();
        OBE.ui.openDialog(dialog);
        loadCourses();
    });

    function reset() {
        items = [];
        review = null;
        savedAny = false;
        selectedCourse = "";
        description.value = "";
        details.value = "";
        dialog.querySelectorAll('input[name="cloAiLevel"]').forEach(l => { l.checked = true; });
        fillClos();
        showView("edit");
        setMode("generate");
    }

    dialog.addEventListener("close", function (event) {
        if (event.target !== dialog) return;
        if (request) request.abort();
        reloadList();
    });

    dialog.querySelectorAll("[data-clo-mode]").forEach(b => b.addEventListener("click", () => setMode(b.dataset.cloMode)));

    // Suggestions belong to one course.
    courseSelect.addEventListener("change", async function () {
        const wanted = courseSelect.value;
        if (hasWork()) {
            courseSelect.value = selectedCourse;
            const discard = await OBE.ui.confirm({
                title: uiText("Change the course?", "تغيير المقرر؟"),
                message: uiText("The suggestions that are not saved will be discarded.", "ستُحذف الاقتراحات غير المحفوظة."),
                confirmLabel: uiText("Change course", "تغيير المقرر"),
                cancelLabel: uiText("Cancel", "إلغاء"),
                danger: true
            });
            if (!discard) return;
            courseSelect.value = wanted;
        }
        selectedCourse = wanted;
        items = [];
        review = null;
        status.textContent = "";
        fillClos();
        render();
    });
    cloSelect.addEventListener("change", function () { review = null; status.textContent = ""; render(); });

    runButton.addEventListener("click", run);
    saveButton.addEventListener("click", openConfirm);
    backButton.addEventListener("click", () => showView("edit"));
    confirmButton.addEventListener("click", save);
});
