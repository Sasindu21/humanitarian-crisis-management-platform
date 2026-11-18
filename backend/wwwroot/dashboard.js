const get = (id) => document.getElementById(id);
const requestForm = get("request");
let cases = [];
let selectedId = null;

function element(tag, value, className) {
  const node = document.createElement(tag);
  if (value !== undefined) node.textContent = value;
  if (className) node.className = className;
  return node;
}

async function api(path = "", data) {
  const response = await fetch("/api/demo/requests" + path, data === undefined ? {} : {
    method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(data)
  });
  if (!response.ok) {
    const error = await response.json().catch(() => ({}));
    throw new Error(error.message || "The API could not complete the request.");
  }
  return response.json();
}

function status(message, error = false) {
  get("status").textContent = message;
  get("status").className = error ? "error" : "";
}

function lastReview(item) {
  return item.reviews.at(-1);
}

function isFinal(item) {
  return ["Approve", "Override", "Reject"].includes(lastReview(item)?.action);
}

function badge(priority) {
  return element("span", priority, "badge " + priority.toLowerCase());
}

function render() {
  get("total").textContent = cases.length;
  get("pending").textContent = cases.filter(item => !isFinal(item)).length;
  get("critical").textContent = cases.filter(item => item.recommendation.priority === "Critical").length;
  renderQueue();
  renderReview(cases.find(item => item.id === selectedId));
}

const severity = { Critical: 4, High: 3, Medium: 2, Low: 1 };

function renderQueue() {
  const search = get("queue-search").value.trim().toLowerCase();
  const state = get("queue-state").value;
  const priority = get("queue-priority").value;
  const visible = cases.filter(item => {
    if (priority !== "all" && item.recommendation.priority !== priority) return false;
    if (state === "reviewed" && !isFinal(item)) return false;
    if (state === "pending" && isFinal(item)) return false;
    if (state === "verification" && (isFinal(item) || !item.recommendation.needsVerification)) return false;
    return [item.category, item.location, item.description].some(value => value.toLowerCase().includes(search));
  }).sort((a, b) => Number(isFinal(a)) - Number(isFinal(b))
    || severity[b.recommendation.priority] - severity[a.recommendation.priority]
    || Date.parse(a.submittedAt) - Date.parse(b.submittedAt));

  get("queue-count").textContent = `${visible.length} of ${cases.length} requests`;
  const queue = get("queue");
  queue.replaceChildren();
  if (visible.length === 0) {
    queue.append(element("p", cases.length ? "No requests match these filters." : "New requests appear here.", "empty"));
  }
  for (const item of visible) {
    const button = element("button", undefined, "case");
    button.type = "button";
    button.dataset.caseId = item.id;
    button.setAttribute("aria-pressed", String(item.id === selectedId));
    const title = element("span", item.category + " · " + item.location, "case-main");
    const review = lastReview(item);
    const reviewLabel = isFinal(item) ? ({ Approve: "Approved", Override: "Overridden", Reject: "Rejected" })[review.action]
      : review?.action === "Defer" ? "Deferred" : "Awaiting review";
    title.append(element("small", reviewLabel +
      (item.recommendation.needsVerification && !isFinal(item) ? " · Needs verification" : ""), "muted"));
    button.append(title, badge(item.recommendation.priority));
    button.onclick = () => {
      selectedId = item.id;
      render();
      Array.from(queue.querySelectorAll("button")).find(row => row.dataset.caseId === selectedId)?.focus();
    };
    queue.append(button);
  }
}

get("queue-search").addEventListener("input", renderQueue);
get("queue-state").addEventListener("change", renderQueue);
get("queue-priority").addEventListener("change", renderQueue);

function renderReview(item) {
  const detail = get("detail");
  detail.replaceChildren();
  if (!item) {
    detail.append(element("p", "Submit a request to see the AI recommendation and review options.", "empty"));
    return;
  }
  detail.append(element("h3", item.category + " · " + item.location),
    element("p", item.people + " affected · " + new Date(item.submittedAt).toLocaleString(), "muted"),
    element("p", item.description, "description"));

  const assessment = element("div", undefined, "assessment");
  const suggestion = item.recommendation;
  const reasons = element("ul");
  for (const reason of suggestion.reasons) reasons.append(element("li", reason));
  assessment.append(element("h3", "AI recommendation"), badge(suggestion.priority),
    element("p", "Score " + suggestion.score + "/100 · " + suggestion.confidence, "muted"),
    reasons, element("p", "Rule-based assessment of English text. Requires coordinator review.", "muted"));
  if (suggestion.needsVerification) {
    assessment.append(element("p", "Verify the reported circumstances before deciding.", "decision"));
  }
  detail.append(assessment);

  if (!isFinal(item)) {
    const form = element("form");
    form.innerHTML = '<label>Decision<select name="action"><option>Approve</option><option>Override</option><option>Reject</option><option>Defer</option></select></label>'
      + '<label>Override priority<select name="priority"><option>Low</option><option>Medium</option><option>High</option><option>Critical</option></select></label>'
      + '<label>Reason<textarea name="note" rows="2" maxlength="500"></textarea></label><button>Save review</button>';
    const action = form.elements.action;
    const priority = form.elements.priority;
    const note = form.elements.note;
    const toggle = () => {
      priority.parentElement.hidden = action.value !== "Override";
      priority.parentElement.style.display = action.value === "Override" ? "" : "none";
      priority.disabled = action.value !== "Override";
      note.required = ["Override", "Reject"].includes(action.value);
    };
    action.onchange = toggle;
    toggle();
    form.onsubmit = async (event) => {
      event.preventDefault();
      const button = form.querySelector("button");
      button.disabled = true;
      try {
        const result = await api("/" + item.id + "/review", Object.fromEntries(new FormData(form)));
        cases = cases.map(row => row.id === result.id ? result : row);
        render();
        status("Coordinator decision saved.");
      } catch (error) { status(error.message, true); }
      finally { button.disabled = false; }
    };
    detail.append(form);
  }

  const history = element("div", undefined, "history");
  history.append(element("h3", "Audit history"));
  if (!item.reviews.length) history.append(element("p", "Awaiting coordinator decision.", "muted"));
  for (const review of item.reviews) {
    history.append(element("p", review.action + (review.priority ? " · " + review.priority : ""), "decision"),
      element("p", review.reviewer + " · " + new Date(review.at).toLocaleString(), "muted"));
    if (review.note) history.append(element("p", review.note));
  }
  detail.append(history);
}

get("sample").onclick = () => {
  const fields = requestForm.elements;
  fields.category.value = "Rescue";
  fields.people.value = 6;
  fields.location.value = "Kalutara";
  fields.description.value = "Six people are trapped on the upper floor. Rising water has cut off the exit.";
  fields.category.focus();
};

requestForm.onsubmit = async (event) => {
  event.preventDefault();
  const data = Object.fromEntries(new FormData(requestForm));
  data.people = Number(data.people);
  const button = requestForm.querySelector("button");
  button.disabled = true;
  try {
    const result = await api("", data);
    cases = [result, ...cases];
    selectedId = result.id;
    requestForm.reset();
    render();
    status("Request saved. Review the AI recommendation.");
  } catch (error) { status(error.message, true); }
  finally { button.disabled = false; }
};

api().then(result => {
  cases = result;
  selectedId = cases[0]?.id ?? null;
  render();
}).catch(error => status(error.message, true));
