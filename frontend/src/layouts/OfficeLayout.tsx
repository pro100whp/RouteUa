import { useState } from 'react';
import { Outlet, useLocation } from 'react-router';
import { AppShell } from '@mantine/core';
import { useDisclosure, useLocalStorage } from '@mantine/hooks';
import { ErrorBoundary } from '../components/ErrorBoundary';
import { useAuth } from '../auth/AuthContext';
import { Roles } from '../auth/roles';
import { OnboardingContext } from '../components/onboarding';
import { OnboardingCard } from '../components/OnboardingCard';
import { todayIso } from '../utils/format';
import { CommandPalette } from './CommandPalette';
import { Sidebar } from './Sidebar';
import { TopBar } from './TopBar';
import { WorkDateContext } from './workDate';

export function OfficeLayout() {
  const { user } = useAuth();
  const location = useLocation();
  const [isMenuOpen, { toggle, close }] = useDisclosure();
  const [isCollapsed, setIsCollapsed] = useLocalStorage({ key: 'routeua.sidebar-collapsed', defaultValue: false, getInitialValueInEffect: false });

  const [date, setDate] = useState(todayIso);
  const [seenLink, setSeenLink] = useState<string | null>(null);
  const linkDate = new URLSearchParams(location.search).get('date');
  if (linkDate && seenLink !== location.key) {
    setSeenLink(location.key);
    setDate(linkDate);
  }

  const [guideStep, setGuideStep] = useState(-1);
  const isGuideOpen = guideStep >= 0 && user?.role !== Roles.PlatformAdmin;

  return (
    <WorkDateContext value={{ date, setDate }}>
      <AppShell layout="alt" header={{ height: 52 }} padding="md"
        navbar={{ width: isCollapsed ? 60 : 220, breakpoint: 'sm', collapsed: { mobile: !isMenuOpen } }}>
        <AppShell.Header><TopBar isMenuOpen={isMenuOpen} onMenu={toggle} /></AppShell.Header>
        <AppShell.Navbar><Sidebar collapsed={isCollapsed} onToggle={() => setIsCollapsed(!isCollapsed)} onNavigate={close} /></AppShell.Navbar>
        <AppShell.Main className="app-main">
          <OnboardingContext value={{ start: () => setGuideStep(0) }}>
            <ErrorBoundary key={location.pathname}><Outlet /></ErrorBoundary>
          </OnboardingContext>
          {isGuideOpen && <OnboardingCard step={guideStep} onStep={setGuideStep} onClose={() => setGuideStep(-1)} />}
        </AppShell.Main>
      </AppShell>
      {user?.role !== Roles.PlatformAdmin && <CommandPalette />}
    </WorkDateContext>
  );
}
