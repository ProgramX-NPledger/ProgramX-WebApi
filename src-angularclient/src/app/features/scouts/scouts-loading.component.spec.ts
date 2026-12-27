import { pickLoadingMessage, SCOUTS_LOADING_MESSAGES } from './scouts-loading.component';

describe('pickLoadingMessage', () => {
  it('covers the full range of messages without overflowing', () => {
    expect(pickLoadingMessage(() => 0)).toBe(SCOUTS_LOADING_MESSAGES[0]);
    expect(pickLoadingMessage(() => 0.9999)).toBe(SCOUTS_LOADING_MESSAGES[SCOUTS_LOADING_MESSAGES.length - 1]);
    expect(pickLoadingMessage(() => 1)).toBe(SCOUTS_LOADING_MESSAGES[SCOUTS_LOADING_MESSAGES.length - 1]);
  });
});
