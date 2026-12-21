import { useEffect, useState } from 'react';
import { LecturerApp } from './lecturer/LecturerApp';
import { StudentApp } from './student/StudentApp';

export type AppRole = 'lecturer' | 'student';

function detectIsMobile(): boolean {
  if (typeof window === 'undefined') return false;
  const params = new URLSearchParams(window.location.search);
  const mode = params.get('mode')?.toLowerCase();
  if (mode === 'student' || mode === 'mobile' || window.location.pathname.startsWith('/student')) return true;
  if (mode === 'lecturer' || mode === 'teacher' || mode === 'web') return false;

  const isSmallScreen = window.innerWidth <= 900;
  const isMobileUA = /Android|iPhone|iPad|iPod|Mobile|webOS|BlackBerry|IEMobile|Opera Mini/i.test(
    navigator.userAgent
  );
  return isSmallScreen || isMobileUA;
}

export default function App() {
  const [isMobile, setIsMobile] = useState<boolean>(() => detectIsMobile());

  useEffect(() => {
    const update = () => setIsMobile(detectIsMobile());
    window.addEventListener('resize', update);
    window.addEventListener('popstate', update);
    return () => {
      window.removeEventListener('resize', update);
      window.removeEventListener('popstate', update);
    };
  }, []);

  if (isMobile) {
    return <StudentApp onExit={() => setIsMobile(false)} />;
  }

  return <LecturerApp onExit={() => setIsMobile(true)} />;
}
