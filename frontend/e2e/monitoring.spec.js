import { ANANYA, expect, openQuiz, openQuizSection, signIn, test } from "./support.js";

const AWAY_MS = 2500; // the app records an absence of more than 2 seconds

/**
 * Playwright keeps every page visible, also behind another tab, so the browser's signal that the
 * student left the tab or came back is given by hand. Everything that follows it is the real app.
 */
async function signalTabVisibility(page, state) {
  await page.evaluate((value) => {
    Object.defineProperty(document, "visibilityState", { configurable: true, value });
    document.dispatchEvent(new Event("visibilitychange"));
  }, state);
}

test("a copy attempt and leaving the tab show up for the examiner", async ({
  page,
  examinerPage,
}) => {
  await openQuizSection(examinerPage, "Live monitor");
  await expect(examinerPage.getByText("Live", { exact: true })).toBeVisible(); // connected
  await signIn(page, ANANYA);
  await openQuiz(page);

  await page.keyboard.press("ControlOrMeta+C");
  await expect(page.getByText("Copying is not allowed during the exam.")).toBeVisible();

  await signalTabVisibility(page, "hidden");
  const lock = page.getByRole("dialog", { name: "Paper locked" });
  await expect(lock).toContainText("You switched to another tab or app.");
  await page.waitForTimeout(AWAY_MS);
  await signalTabVisibility(page, "visible");
  await lock.getByRole("button", { name: "Return to the exam" }).click();
  await expect(lock).toBeHidden();

  // The live monitor updates by itself; the activity log has the details.
  const student = examinerPage.getByRole("row").filter({ hasText: ANANYA.name });
  await expect(student).toContainText("Copy (1)");
  await expect(student).toContainText("Tab switch (1)");
  await examinerPage.getByRole("tab", { name: "Activity log" }).click();
  await expect(student.filter({ hasText: "Tried to copy text." })).toBeVisible();
  await expect(student.filter({ hasText: "The exam tab was hidden" })).toBeVisible();
});
