import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useState } from 'react';
import { expect, it, vi } from 'vitest';

import { MonthField } from './MonthField';

it('mantém a digitação parcial no campo de texto e aplica apenas um mês válido', async () => {
  const user = userEvent.setup();
  const onChange = vi.fn();

  function MonthPicker() {
    const [month, setMonth] = useState('2026-10');
    return (
      <MonthField
        month={month}
        onChange={(value) => {
          setMonth(value);
          onChange(value);
        }}
      />
    );
  }

  // Reproduz a substituição por texto em navegadores sem o seletor de mês nativo.
  const nativeTypeSetter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'type')!.set!;
  const typeSetter = vi.spyOn(HTMLInputElement.prototype, 'type', 'set').mockImplementation(function (
    this: HTMLInputElement,
    value,
  ) {
    nativeTypeSetter.call(this, value === 'month' ? 'text' : value);
  });

  try {
    render(<MonthPicker />);
    const input = screen.getByLabelText<HTMLInputElement>('Mês');
    await user.clear(input);
    await user.type(input, '2026-1');
    expect(input).toHaveValue('2026-1');
    expect(onChange).not.toHaveBeenCalled();

    await user.type(input, '1');
    expect(input).toHaveValue('2026-11');
    expect(onChange).toHaveBeenCalledExactlyOnceWith('2026-11');

    await user.clear(input);
    await user.type(input, '2026-0');
    await user.tab();
    expect(input).toHaveValue('2026-11');
    expect(onChange).toHaveBeenCalledTimes(1);
  } finally {
    typeSetter.mockRestore();
  }
});
