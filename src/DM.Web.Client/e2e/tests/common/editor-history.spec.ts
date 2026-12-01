import type { Page } from "@playwright/test";

import { expect } from "../../fixtures/auth";
import { test, type Role, type Target } from "../../fixtures/roles";

/**
 * What only a browser has: the undo history of the BBCode field and the
 * clipboard of the visual mode. A tag written by a button or a chord goes into
 * the field's history, so Ctrl+Z takes back the tag and not what was typed
 * before it; a blank line copied in the visual mode is pasted back as one.
 * The chords are ControlOrMeta, which Playwright resolves by the platform, so
 * every browser of the config runs them. Copy and paste are events sent in the
 * page with a DataTransfer of their own: the editor fills it on copy and reads
 * it on paste, and the machine's clipboard, missing on some CI runners, is
 * never touched.
 */
const TOPIC = "/forum/general/5";
const EDITOR = "main#main .bbcode-editor-wrapper";

/** Opens the topic as a user and waits for the editor of its comment form. */
const openTopicEditor = async (
  openAs: (role: Role, width: number, target: Target) => Promise<Page>,
) => {
  const page = await openAs("user", 1920, {
    path: TOPIC,
    roles: ["user"],
    ready: EDITOR,
  });
  const editor = page.locator(EDITOR).first();
  await expect(editor).toBeVisible({ timeout: 15000 });
  return { page, editor };
};

test.describe("The history and the clipboard of the editor", () => {
  test("Ctrl+Z after a tag gives back the text before it", async ({
    openAs,
  }) => {
    const { editor } = await openTopicEditor(openAs);
    await editor.getByRole("button", { name: "Режим BBCode" }).click();
    const field = editor.locator(".bbcode-textarea");
    await field.click();
    await field.pressSequentially("test text");
    await field.evaluate((element: HTMLTextAreaElement) =>
      element.setSelectionRange(0, 4),
    );

    await editor.getByRole("button", { name: "Жирный" }).click();
    await expect(field).toHaveValue("[b]test[/b] text");
    expect(
      await field.evaluate((element: HTMLTextAreaElement) => [
        element.selectionStart,
        element.selectionEnd,
      ]),
    ).toEqual([3, 7]);

    await field.press("ControlOrMeta+i");
    await expect(field).toHaveValue("[b][i]test[/i][/b] text");

    await field.press("ControlOrMeta+z");
    await expect(field).toHaveValue("[b]test[/b] text");
    await field.press("ControlOrMeta+z");
    await expect(field).toHaveValue("test text");
  });

  test('a copied "one", blank line, "two" pastes with the blank line', async ({
    openAs,
  }) => {
    const { page, editor } = await openTopicEditor(openAs);
    const visual = editor.locator(".wysiwyg-content [contenteditable='true']");
    await visual.click();
    await page.keyboard.type("one");
    await page.keyboard.press("Enter");
    await page.keyboard.press("Enter");
    await page.keyboard.type("two");

    await page.keyboard.press("ControlOrMeta+a");
    const copied = await visual.evaluate((element) => {
      const clipboardData = new DataTransfer();
      const event = new ClipboardEvent("copy", {
        bubbles: true,
        cancelable: true,
      });
      // Firefox drops the clipboardData init option, so the event carries
      // the DataTransfer as its own property in every engine.
      Object.defineProperty(event, "clipboardData", { value: clipboardData });
      element.dispatchEvent(event);
      return {
        taken: event.defaultPrevented,
        html: clipboardData.getData("text/html"),
        text: clipboardData.getData("text/plain"),
      };
    });
    // The editor wrote the copy itself; its HTML carries the slice it copied.
    expect(copied.taken).toBe(true);
    expect(copied.html).toContain("data-pm-slice");
    expect(copied.text).toBe("one\n\ntwo");

    await page.keyboard.press("ControlOrMeta+End");
    await page.keyboard.press("Enter");
    const pasteTaken = await visual.evaluate((element, { html, text }) => {
      const clipboardData = new DataTransfer();
      clipboardData.setData("text/html", html);
      clipboardData.setData("text/plain", text);
      const event = new ClipboardEvent("paste", {
        bubbles: true,
        cancelable: true,
      });
      Object.defineProperty(event, "clipboardData", { value: clipboardData });
      element.dispatchEvent(event);
      return event.defaultPrevented;
    }, copied);
    expect(pasteTaken).toBe(true);

    await editor.getByRole("button", { name: "Режим BBCode" }).click();
    // The paste stands after the typed text, on lines of its own.
    await expect(editor.locator(".bbcode-textarea")).toHaveValue(
      /^one\n\ntwo\n+one\n\ntwo\n*$/,
    );
  });
});
