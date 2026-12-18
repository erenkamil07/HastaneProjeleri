import { Inter_400Regular, Inter_500Medium, Inter_600SemiBold, Inter_700Bold, useFonts } from '@expo-google-fonts/inter';
import { JetBrainsMono_400Regular, JetBrainsMono_500Medium, JetBrainsMono_700Bold } from '@expo-google-fonts/jetbrains-mono';
import { Stack } from 'expo-router';
import * as SplashScreen from 'expo-splash-screen';
import { StatusBar } from 'expo-status-bar';
import { useEffect } from 'react';
import { DurumSaglayici } from '../durum';
import { R } from '../tema';

SplashScreen.preventAutoHideAsync();

export default function KokDuzen() {
  const [yuklendi] = useFonts({
    Inter_400Regular, Inter_500Medium, Inter_600SemiBold, Inter_700Bold,
    JetBrainsMono_400Regular, JetBrainsMono_500Medium, JetBrainsMono_700Bold,
  });
  useEffect(() => { if (yuklendi) SplashScreen.hideAsync(); }, [yuklendi]);
  if (!yuklendi) return null;
  return (
    <DurumSaglayici>
      <StatusBar style="light" />
      <Stack screenOptions={{ headerShown: false, contentStyle: { backgroundColor: R.zemin }, animation: 'slide_from_right' }}>
        <Stack.Screen name="uygula/[dozId]" options={{ animation: 'slide_from_bottom', gestureEnabled: false }} />
      </Stack>
    </DurumSaglayici>
  );
}
