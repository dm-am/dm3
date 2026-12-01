/**
 * @vitest-environment node
 */

import { describe, it, expect, vi, beforeEach, afterEach } from "vitest";
import { setAccountTimeZone } from "@/shared/lib/utils/timeZone";

/** The zone of the machine, restored after every test that moves the device. */
const MACHINE_ZONE = process.env.TZ;

const { createPoll } = vi.hoisted(() => ({ createPoll: vi.fn() }));

vi.mock("@/entities/poll", () => ({
  usePollsStore: () => ({ createPoll }),
}));

import { useCreatePoll } from "./useCreatePoll";

async function submitted() {
  const form = useCreatePoll();
  form.toggleForm();
  form.pollTitle.value = "Любимый модуль года";
  form.pollOptions.value[0].text = "Первый";
  form.pollOptions.value[1].text = "Второй";
  await form.submitPoll();
  return form;
}

describe("useCreatePoll", () => {
  beforeEach(() => createPoll.mockReset());

  it.each([
    [403, "Недостаточно прав для этого действия"],
    [429, "Слишком много попыток, попробуйте позже"],
    [500, "Недостаточно прав для этого действия"],
    [503, "Недостаточно прав для этого действия"],
  ])("says a failure of status %i in the form", async (status, line) => {
    createPoll.mockResolvedValue({
      data: null,
      error: { status, title: "Недостаточно прав для этого действия" },
    });

    const form = await submitted();

    expect(form.errorMessage.value).toBe(line);
    expect(form.formExpanded.value).toBe(true);
    expect(form.pollTitle.value).toBe("Любимый модуль года");
  });

  it.each([0, 401])(
    "leaves a failure of status %i to the interceptor",
    async (status) => {
      createPoll.mockResolvedValue({
        data: null,
        error: { status, title: "Недостаточно прав для этого действия" },
      });

      const form = await submitted();

      expect(form.errorMessage.value).toBe("");
      // The poll was not created, so the form stays open with what was typed.
      expect(form.formExpanded.value).toBe(true);
      expect(form.pollTitle.value).toBe("Любимый модуль года");
    },
  );

  it("names the field the server refused, not a sentence of its own", async () => {
    createPoll.mockResolvedValue({
      data: null,
      error: {
        status: 400,
        title: "Validation failed",
        errors: { Title: ["Empty"] },
      },
    });

    const form = await submitted();

    expect(form.errorMessage.value).toBe("Название: обязательное поле");
  });

  it("says the server's title for a 400 without fields", async () => {
    createPoll.mockResolvedValue({
      data: null,
      error: { status: 400, title: "Опрос уже закрыт" },
    });

    const form = await submitted();

    expect(form.errorMessage.value).toBe("Опрос уже закрыт");
  });

  it("reads out a refusal the interceptor says nothing about", async () => {
    createPoll.mockResolvedValue({
      data: null,
      error: { status: 409, title: "Такой опрос уже идет" },
    });

    const form = await submitted();

    expect(form.errorMessage.value).toBe("Такой опрос уже идет");
  });

  it("clears the form when the poll was created", async () => {
    createPoll.mockResolvedValue({ data: { id: "p-1" }, error: null });

    const form = await submitted();

    expect(form.errorMessage.value).toBe("");
    expect(form.pollTitle.value).toBe("");
    expect(form.formExpanded.value).toBe(false);
  });

  it("sends the answers as strings, the list CreatePollRequest takes", async () => {
    createPoll.mockResolvedValue({ data: { id: "p-1" }, error: null });

    await submitted();

    expect(createPoll).toHaveBeenCalledWith({
      title: "Любимый модуль года",
      details: null,
      startsUtc: expect.any(String),
      endsUtc: expect.any(String),
      isAnonymous: true,
      options: ["Первый", "Второй"],
    });
  });
});

// The device is in Moscow around each test, so any order or re-run sees the same.
describe("useCreatePoll dates", () => {
  beforeEach(() => {
    process.env.TZ = "Europe/Moscow";
    createPoll.mockReset();
    createPoll.mockResolvedValue({ data: { id: "p-1" }, error: null });
  });

  afterEach(() => {
    vi.useRealTimers();
    setAccountTimeZone(null);
    if (MACHINE_ZONE === undefined) delete process.env.TZ;
    else process.env.TZ = MACHINE_ZONE;
  });

  it("sends 20:00 typed by a reader in Tokyo on a device in Moscow as 20:00 in Tokyo", async () => {
    vi.useFakeTimers({ now: new Date("2026-09-27T12:00:00Z") });
    setAccountTimeZone("Asia/Tokyo");
    const form = useCreatePoll();
    form.pollTitle.value = "Любимый модуль года";
    form.pollOptions.value[0].text = "Первый";
    form.pollOptions.value[1].text = "Второй";
    form.pollStartsUtc.value = "2026-10-01T20:00";
    form.pollEndsUtc.value = "2026-10-08T20:00";

    await form.submitPoll();

    expect(createPoll).toHaveBeenCalledWith(
      expect.objectContaining({
        startsUtc: "2026-10-01T11:00:00.000Z",
        endsUtc: "2026-10-08T11:00:00.000Z",
      }),
    );
  });

  it("opens on the account's clock", () => {
    vi.useFakeTimers({ now: new Date("2026-09-27T12:00:00Z") });
    setAccountTimeZone("Asia/Tokyo");

    const form = useCreatePoll();

    expect(form.pollStartsUtc.value).toBe("2026-09-27T21:00");
    expect(form.pollEndsUtc.value).toBe("2026-10-04T21:00");
  });

  it("asks for a cleared date instead of hanging the form", async () => {
    const form = useCreatePoll();
    form.pollTitle.value = "Любимый модуль года";
    form.pollOptions.value[0].text = "Первый";
    form.pollOptions.value[1].text = "Второй";
    form.pollStartsUtc.value = "";

    await form.submitPoll();

    expect(createPoll).not.toHaveBeenCalled();
    expect(form.errorMessage.value).toBe("Укажите начало и окончание опроса");
    expect(form.isSubmitting.value).toBe(false);
  });
});

describe("useCreatePoll bounds", () => {
  beforeEach(() => {
    createPoll.mockReset();
    createPoll.mockResolvedValue({ data: { id: "p-1" }, error: null });
    vi.useFakeTimers({ now: new Date("2026-10-06T02:30:00Z") });
    // Pinned on the account: a vitest worker on Linux keeps the TZ it started with, and CI runs in UTC.
    setAccountTimeZone("Europe/Moscow");
  });

  afterEach(() => {
    vi.useRealTimers();
    setAccountTimeZone(null);
  });

  const filled = () => {
    const form = useCreatePoll();
    form.pollTitle.value = "Любимый модуль года";
    form.pollOptions.value[0].text = "Первый";
    form.pollOptions.value[1].text = "Второй";
    return form;
  };

  it("offers now as the start, and takes no earlier one", () => {
    const form = filled();
    expect(form.pollStartsUtc.value).toBe("2026-10-06T05:30");
    expect(form.startsMin.value).toBe("2026-10-06T05:30");
  });

  it("asks the end to come more than a day after the start, within a year", () => {
    const form = filled();
    form.pollStartsUtc.value = "2026-10-10T12:00";
    expect(form.endsMin.value).toBe("2026-10-11T12:01");
    expect(form.endsMax.value).toBe("2027-10-06T05:29");
  });

  it("does not send while a field says what is wrong with it", async () => {
    const form = filled();
    form.endsReason.value = "Не раньше 07.10.2026 05:31";

    await form.submitPoll();

    expect(createPoll).not.toHaveBeenCalled();
    expect(form.errorMessage.value).toBe("Проверьте начало и окончание опроса");
  });

  it("sends the start it offered as the moment the form is sent", async () => {
    const form = filled();
    vi.setSystemTime(new Date("2026-10-06T02:41:17Z"));

    await form.submitPoll();

    expect(createPoll).toHaveBeenCalledWith(
      expect.objectContaining({ startsUtc: "2026-10-06T02:41:17.000Z" }),
    );
  });

  it("sends a start ahead as it was typed", async () => {
    const form = filled();
    form.pollStartsUtc.value = "2026-10-07T09:00";

    await form.submitPoll();

    expect(createPoll).toHaveBeenCalledWith(
      expect.objectContaining({ startsUtc: "2026-10-07T06:00:00.000Z" }),
    );
  });
});
