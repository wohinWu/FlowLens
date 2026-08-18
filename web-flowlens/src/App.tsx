import { Navigate, Route, Routes } from "react-router-dom";
import { ToastStack } from "./components/ToastStack";
import { FirstRunGuide } from "./components/FirstRunGuide";
import { useFlowLensRuntime } from "./hooks/useFlowLensRuntime";
import { JournalPage } from "./pages/JournalPage";
import { MapPage } from "./pages/MapPage";
import { NewObservationPage } from "./pages/NewObservationPage";
import { ReportsPage } from "./pages/ReportsPage";
import { TelescopePage } from "./pages/TelescopePage";
import { ThreadsPage } from "./pages/ThreadsPage";
import { WelcomePage } from "./pages/WelcomePage";

export default function App() {
  useFlowLensRuntime();
  return (
    <>
      <Routes>
        <Route path="/" element={<WelcomePage />} />
        <Route path="/new" element={<NewObservationPage />} />
        <Route path="/map" element={<MapPage />} />
        <Route path="/threads" element={<ThreadsPage />} />
        <Route path="/reports" element={<ReportsPage />} />
        <Route path="/telescope/:nodeId" element={<TelescopePage />} />
        <Route path="/journal" element={<JournalPage />} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
      <FirstRunGuide />
      <ToastStack />
    </>
  );
}
