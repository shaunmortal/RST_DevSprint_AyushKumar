import {
  ANANYA,
  enterPaper,
  expect,
  openQuiz,
  openQuizSection,
  option,
  QUIZ,
  RAHUL,
  signIn,
  test,
} from "./support.js";

test("a student takes the quiz and sees the marks once the examiner publishes them", async ({
  page,
  examinerPage,
}) => {
  // Three right answers, one wrong and two questions left open: 6 of 15 marks, the pass mark.
  const answers = ["sealed", "Queue", "await", "401 Unauthorized"];
  const nextQuestion = page.getByRole("button", { name: "Save & Next" });
  await signIn(page, RAHUL);
  await openQuiz(page);

  for (const answer of answers) {
    await option(page, answer).check();
    await nextQuestion.click();
  }
  await expect(page.getByText("All answers saved")).toBeVisible();

  await page.reload();
  await enterPaper(page);
  for (const answer of answers) {
    await expect(option(page, answer)).toBeChecked();
    await nextQuestion.click();
  }

  await page.getByRole("button", { name: "Submit", exact: true }).click();
  await page
    .getByRole("dialog", { name: "Submit your exam?" })
    .getByRole("button", { name: "Submit exam" })
    .click();
  await expect(page.getByRole("heading", { name: "Exam submitted" })).toBeVisible();

  // Hidden until published: the list shows only the result that was already out.
  const studentResult = page.getByRole("row").filter({ hasText: QUIZ });
  await page.getByRole("link", { name: "My results" }).click();
  await expect(
    page.getByRole("row").filter({ hasText: "Data Structures Mock Test" }),
  ).toBeVisible();
  await expect(studentResult).toBeHidden();

  await openQuizSection(examinerPage, "Results");
  const examinerResult = examinerPage.getByRole("row").filter({ hasText: RAHUL.name });
  await expect(examinerResult).toContainText("6 / 15");
  await expect(examinerResult).toContainText("Passed");
  await examinerPage.getByRole("button", { name: "Publish results" }).click();
  await expect(examinerPage.getByText("Results are published")).toBeVisible();

  await page.reload();
  await expect(studentResult).toContainText("6 / 15");
  await expect(studentResult).toContainText("Passed");
});

test("an answer given without a network is kept and sent when the network is back", async ({
  page,
  context,
  browser,
}) => {
  await signIn(page, ANANYA);
  await openQuiz(page);

  await context.setOffline(true);
  await option(page, "sealed").check();
  // The status changes to "Offline" only after a save has really failed to reach the server.
  await expect(page.getByText("Offline – answers kept on this device, will retry")).toBeVisible();
  await expect(page.getByText("1 answer kept on this device will be sent")).toBeVisible();

  await context.setOffline(false);
  await expect(page.getByText("All answers saved")).toBeVisible();

  // Another device has no copy of its own, so the answer it shows came from the server.
  const otherDevice = await browser.newContext();
  const otherPage = await otherDevice.newPage();
  await signIn(otherPage, ANANYA);
  await openQuiz(otherPage);
  await expect(option(otherPage, "sealed")).toBeChecked();
  await otherDevice.close();
});
