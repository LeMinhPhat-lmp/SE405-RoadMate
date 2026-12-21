import { defaultI18nProvider, type I18nProvider } from 'react-admin';
import { translateViOverride } from './viMessages';

export const viI18nProvider: I18nProvider = {
  translate(key: string, options?: Record<string, unknown>) {
    const translated = translateViOverride(key, options);
    if (translated !== null) {
      return translated;
    }
    return defaultI18nProvider.translate(key, options);
  },
  changeLocale: () => Promise.resolve(),
  getLocale: () => 'vi',
};
