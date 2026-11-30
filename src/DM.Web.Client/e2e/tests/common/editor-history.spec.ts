import { expect } from "../../fixtures/auth";
import { test } from "../../fixtures/roles";

/**
 * What only a browser has: the undo history of the BBCode field and the
 * clipboard of the visual mode. A tag written by a button or a chord goes into
 * the field's history, so Ctrl+Z takes back the tag and not what was typed
 * before it; a blank line copied in the visual mode is pasted back as one.
 */
const TOPIC = "/forum/general/5";
const EDITOR = "main#main .bbcode-editor-wrapper";

test.describe("The history and the clipboard of the editor", () => {
  test.skip(
    ({ browserName }) => browserName !== "chromium",
    "the keys of the clipboard and of the history are the desktop Chrome ones",
  );

  test("Ctrl+Z after a tag gives back the text before it", async ({
    openAs,
  }) => {
    const page = await openAs("user", 1920, {
      path: TOPIC,
      roles: ["user"],
      ready: EDITOR,
    });
    const editor = page.locator(EDITOR).first();
    await expect(editor).toBeVisible({ timeout: 15000 });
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

    await field.press("Control+i");
    await expect(field).toHaveValue("[b][i]test[/i][/b] text");

    await field.press("Control+z");
    await expect(field).toHaveValue("[b]test[/b] text");
    await field.press("Control+z");
    await expect(field).toHaveValue("test text");
  });

  test('a copied "one", blank line, "two" pastes with the blank line', async ({
    openAs,
  }) => {
    const page = await openAs("user", 1920, {
      path: TOPIC,
      roles: ["user"],
      ready: EDITOR,
    });
    const editor = page.locator(EDITOR).first();
    await expect(editor).toBeVisible({ timeout: 15000 });
    const visual = editor.locator(".ProseMirror");
    await visual.click();
    await page.keyboard.type("one");
    await page.keyboard.press("Enter");
    await page.keyboard.press("Enter");
    await page.keyboard.type("two");

    await page.keyboard.press("Control+a");
    await page.keyboard.press("Control+c");
    await page.keyboard.press("Control+End");
    await page.keyboard.press("Enter");
    await page.keyboard.press("Control+v");

    await editor.getByRole("button", { name: "Режим BBCode" }).click();
    // The paste stands after the typed text, on lines of its own.
    await expect(editor.locator(".bbcode-textarea")).toHaveValue(
      /^one\n\ntwo\n+one\n\ntwo\n*$/,
    );
  });
});
