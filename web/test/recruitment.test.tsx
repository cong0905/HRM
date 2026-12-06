import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { RecruitmentPage } from "../src/features/personnel/PersonnelRecordsPage";

const { request } = vi.hoisted(() => ({ request: vi.fn() }));

vi.mock("../src/api/client", async importOriginal => ({
  ...await importOriginal<typeof import("../src/api/client")>(),
  secureFetch: request,
}));
vi.mock("../src/context/AuthContext", () => ({ useAuth: () => ({ hasPermission: () => true }) }));

const job = { id: "job-1", title: "Tin kiểm thử", openings: 1, status: "paused", minSalary: "0.00", rowVersion: "job-version" };
const cv = "https://example.invalid/resume.pdf";
const candidateWithCv = { id: "candidate-1", fullName: "Ứng viên có CV", jobPostingId: job.id, status: "applied", resumeUrl: cv };
const candidateWithLocalFile = {
  id: "candidate-2", fullName: "Ứng viên dùng tệp cục bộ", jobPostingId: job.id, status: "applied", resumeUrl: "file:///C:/resume.pdf",
};
const interview = {
  id: "interview-1", candidateId: candidateWithCv.id, round: 1,
  scheduledAt: "2026-12-10T02:30:00Z", status: "scheduled", rowVersion: "interview-version",
};
const uiTimeout = { timeout: 15_000 };

function renderRecruitment(tab: string) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false, gcTime: 0 } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter initialEntries={[`/recruitment?tab=${tab}`]}><RecruitmentPage /></MemoryRouter>
    </QueryClientProvider>,
  );
}

describe("Recruitment actions", () => {
  beforeEach(() => {
    request.mockReset();
    const records: Record<string, unknown[]> = {
      jobs: [job], candidates: [candidateWithCv, candidateWithLocalFile], interviews: [interview], departments: [],
    };
    request.mockImplementation(async (url: string, init?: RequestInit) => {
      if (init?.method === "PUT") return Response.json({});
      const key = url.split("?")[0]?.split("/").at(-1) ?? "";
      const items = records[key];
      if (!items) throw new Error(`Unexpected recruitment request: ${url}`);
      return Response.json({ items, totalCount: items.length });
    });
  });

  it.each([
    ["jobs", "Số lượng cần tuyển", "job-1", "openings", "job-version"],
    ["interviews", "Vòng phỏng vấn", "interview-1", "round", "interview-version"],
  ])("saves an integer field in %s", async (tab, label, id, field, rowVersion) => {
    renderRecruitment(tab);
    fireEvent.click(await screen.findByRole("button", { name: "Sửa" }, uiTimeout));
    const editor = await screen.findByRole("dialog", { name: /Sửa/ }, uiTimeout);
    const number = within(editor).getByRole("spinbutton", { name: label });
    fireEvent.change(number, { target: { value: "7" } });
    fireEvent.blur(number);
    fireEvent.click(within(editor).getByRole("button", { name: "Lưu" }));

    await waitFor(() => {
      const save = request.mock.calls.find(([path, init]) =>
        path === `/api/v1/recruitment/${tab}/${id}` && init?.method === "PUT");
      expect(save).toBeDefined();
      expect(JSON.parse(save![1].body)).toMatchObject({ [field]: 7, rowVersion });
    }, uiTimeout);
  }, 60_000);

  it("opens only browser URLs in a separate context", async () => {
    renderRecruitment("candidates");
    await screen.findByText(candidateWithLocalFile.fullName, {}, uiTimeout);
    const link = screen.getByRole("link", { name: "Mở CV" });
    expect(link).toHaveAttribute("href", cv);
    expect(link).toHaveAttribute("target", "_blank");
    expect(link).toHaveAttribute("rel", "noopener noreferrer");
  });
});
