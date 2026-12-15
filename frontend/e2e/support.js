import { expect, test as base } from "@playwright/test";

// The demo accounts the API creates in an empty database (see README.md).
const EXAMINER = { email: "examiner@invigilo.test", password: "Examiner@123" };

// One attempt per student and exam: Rahul takes the quiz from start to result. Ananya's attempt
// stays open, so the offline and the monitoring test share it and run in any order.
export const RAHUL = {
  name: "Rahul Verma",
  email: "student1@invigilo.test",
  password: "Student@123",
};
export const ANANYA = {
  name: "Ananya Gupta",
  email: "student2@invigilo.test",
  password: "Student@123",
};

export const QUIZ = "C# and Web Basics Quiz";

export async function submitSignIn(page, { email, password }) {
  await page.goto("/login");
  await page.getByLabel("Email").fill(email);
  await page.getByLabel("Password").fill(password);
  await page.getByRole("button", { name: "Sign in" }).click();
}

export async function signIn(page, account) {
  await submitSignIn(page, account);
  await expect(page.getByRole("button", { name: "Log out" })).toBeVisible();
}

/** Passes the pre-exam screen. The exam needs full screen, which Chrome allows for a real click. */
export async function enterPaper(page) {
  await page.getByRole("checkbox", { name: /I have read the instructions/ }).check();
  await page.getByRole("button", { name: /^(Start|Resume) exam$/ }).click();
  await expect(page.getByRole("heading", { name: "Question No. 1" })).toBeVisible();
  await expect(page.locator("html:fullscreen")).toBeVisible();
  await expect(page.getByRole("dialog", { name: "Paper locked" })).toBeHidden();
}

/** Starts the quiz from the student's exam list, or resumes it. */
export async function openQuiz(page) {
  await page
    .getByRole("article")
    .filter({ hasText: QUIZ })
    .getByRole("link", { name: /^(Start|Resume) exam$/ })
    .click();
  await enterPaper(page);
}

export function option(page, text) {
  return page.getByRole("radio", { name: text, exact: true });
}

/** Opens one section ("Results", "Live monitor"...) of the quiz as its examiner. */
export async function openQuizSection(page, section) {
  await page.getByRole("link", { name: "Exams", exact: true }).click();
  await page.getByRole("link", { name: QUIZ }).click();
  await page.getByRole("tab", { name: section }).click();
}

/** `page` belongs to the student; `examinerPage` is a second, separate browser session. */
export const test = base.extend({
  examinerPage: async ({ browser }, provide) => {
    const context = await browser.newContext();
    const examinerPage = await context.newPage();
    await signIn(examinerPage, EXAMINER);
    await provide(examinerPage);
    await context.close();
  },
});

export { expect };
