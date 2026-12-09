import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";
import {
  Alert,
  AlertIcon,
  Button,
  FormControl,
  FormErrorMessage,
  FormHelperText,
  FormLabel,
  Input,
  InputGroup,
  InputLeftAddon,
  Modal,
  ModalBody,
  ModalCloseButton,
  ModalContent,
  ModalFooter,
  ModalHeader,
  ModalOverlay,
  Select,
  SimpleGrid,
  Stack,
  Textarea,
} from "@chakra-ui/react";
import ImagePicker from "./ImagePicker";
import { ROOM_CATEGORY_IDS, roomCategoryName } from "../../i18n/names";
import { adminCreateRoom, adminUpdateRoom } from "../../services/admin";

const EMPTY = { name: "", description: "", number: "", price: "", category: "1" };

// Same limits as Create/UpdateRoomCommandValidator on the backend.
const validate = (v, isEdit, fileCount, takenNumbers, t) => ({
  name:
    (!v.name.trim() && t("admin.rooms.form.errors.name")) ||
    (v.name.trim().length < 3 && t("forms.minChars", { count: 3 })) ||
    (v.name.length > 100 && t("forms.maxChars", { count: 100 })),
  description: (!v.description.trim() && t("admin.rooms.form.errors.description")) || (v.description.length > 3000 && t("forms.maxChars", { count: 3000 })),
  number:
    !isEdit &&
    ((!(Number(v.number) > 0) && t("admin.rooms.form.errors.number")) ||
      (!Number.isInteger(Number(v.number)) && t("admin.rooms.form.errors.whole")) ||
      (takenNumbers.includes(Number(v.number)) && t("admin.rooms.form.errors.taken", { number: v.number }))),
  price: !(Number(v.price) > 0) && t("forms.pricePositive"),
  images: !isEdit && fileCount === 0 && t("forms.addPhoto"),
});

/** Create a room (room = null) or edit one (room = API room details). */
function RoomFormModal({ isOpen, onClose, hotelId, room, takenNumbers = [], onSaved }) {
  const { t } = useTranslation();
  const isEdit = Boolean(room);
  const [values, setValues] = useState(EMPTY);
  const [files, setFiles] = useState([]);
  const [touched, setTouched] = useState({});
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!isOpen) return;
    setValues(
      room
        ? {
            name: room.name ?? "",
            description: room.description ?? "",
            number: String(room.number),
            price: String(room.price),
            // Category 0 exists in old data but isn't a valid enum value: default to "One bed".
            category: String(ROOM_CATEGORY_IDS.includes(room.category) ? room.category : 1),
          }
        : EMPTY
    );
    setFiles([]);
    setTouched({});
    setError("");
  }, [isOpen, room]);

  const errors = validate(values, isEdit, files.length, takenNumbers, t);
  const hasErrors = Object.values(errors).some(Boolean);
  const invalid = (name) => Boolean(touched[name] && errors[name]);

  const field = (name) => ({
    value: values[name],
    onChange: (e) => setValues((v) => ({ ...v, [name]: e.target.value })),
    onBlur: () => setTouched((prev) => ({ ...prev, [name]: true })),
  });

  const handleSubmit = async (e) => {
    e.preventDefault();
    if (hasErrors) {
      setTouched(Object.fromEntries(Object.keys(errors).map((k) => [k, true])));
      return;
    }

    // CreateRoomForm uses Title / PricePerNight, UpdateRoomForm uses Name / Price.
    const data = new FormData();
    data.append(isEdit ? "Name" : "Title", values.name.trim());
    data.append("Description", values.description.trim());
    data.append(isEdit ? "Price" : "PricePerNight", values.price);
    data.append("Category", values.category);
    if (!isEdit) data.append("Number", values.number);
    files.forEach((f) => data.append("Images", f));

    setSaving(true);
    setError("");
    const result = isEdit
      ? await adminUpdateRoom(hotelId, room.number, data)
      : await adminCreateRoom(hotelId, data);
    setSaving(false);

    if (!result.ok) {
      setError(result.message);
      return;
    }
    onSaved(isEdit ? t("admin.rooms.form.updated", { number: room.number }) : t("admin.rooms.form.created", { number: values.number }));
    onClose();
  };

  return (
    <Modal isOpen={isOpen} onClose={saving ? () => {} : onClose} size="2xl" scrollBehavior="inside">
      <ModalOverlay backdropFilter="blur(2px)" />
      <ModalContent as="form" onSubmit={handleSubmit} borderRadius="2xl" noValidate>
        <ModalHeader>{isEdit ? t("admin.rooms.editNumber", { number: room.number }) : t("admin.rooms.form.new")}</ModalHeader>
        <ModalCloseButton isDisabled={saving} />
        <ModalBody>
          <Stack spacing={5}>
            <SimpleGrid columns={{ base: 1, sm: 3 }} spacing={4}>
              <FormControl isRequired={!isEdit} isInvalid={invalid("number")}>
                <FormLabel fontSize="sm">{t("admin.rooms.form.number")}</FormLabel>
                <InputGroup>
                  <InputLeftAddon>№</InputLeftAddon>
                  <Input {...field("number")} type="number" min={1} isDisabled={isEdit} autoFocus={!isEdit} />
                </InputGroup>
                {isEdit && <FormHelperText>{t("admin.rooms.form.numberFixed")}</FormHelperText>}
                <FormErrorMessage>{errors.number}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("price")}>
                <FormLabel fontSize="sm">{t("forms.pricePerNight")}</FormLabel>
                <InputGroup>
                  <InputLeftAddon>$</InputLeftAddon>
                  <Input {...field("price")} type="number" min={1} step="0.01" />
                </InputGroup>
                <FormErrorMessage>{errors.price}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired>
                <FormLabel fontSize="sm">{t("admin.rooms.columns.category")}</FormLabel>
                <Select {...field("category")}>
                  {ROOM_CATEGORY_IDS.map((value) => (
                    <option key={value} value={value}>
                      {roomCategoryName(value)}
                    </option>
                  ))}
                </Select>
              </FormControl>
            </SimpleGrid>

            <FormControl isRequired isInvalid={invalid("name")}>
              <FormLabel fontSize="sm">{t("admin.form.name")}</FormLabel>
              <Input {...field("name")} maxLength={100} placeholder={t("admin.rooms.form.namePlaceholder")} autoFocus={isEdit} />
              <FormErrorMessage>{errors.name}</FormErrorMessage>
            </FormControl>

            <FormControl isRequired isInvalid={invalid("description")}>
              <FormLabel fontSize="sm">{t("forms.description")}</FormLabel>
              <Textarea {...field("description")} rows={4} maxLength={3000} />
              <FormHelperText textAlign="right">{values.description.length} / 3000</FormHelperText>
              <FormErrorMessage>{errors.description}</FormErrorMessage>
            </FormControl>

            <FormControl isRequired={!isEdit} isInvalid={invalid("images")}>
              <FormLabel fontSize="sm">{t("forms.photos")}</FormLabel>
              <ImagePicker files={files} onChange={setFiles} existing={room?.images?.filter(Boolean) ?? []} isInvalid={invalid("images")} />
              <FormErrorMessage>{errors.images}</FormErrorMessage>
            </FormControl>

            {error && (
              <Alert status="error" borderRadius="md">
                <AlertIcon />
                {error}
              </Alert>
            )}
          </Stack>
        </ModalBody>
        <ModalFooter gap={3}>
          <Button variant="ghost" onClick={onClose} isDisabled={saving}>
            {t("common.cancel")}
          </Button>
          <Button type="submit" isLoading={saving} loadingText={files.length ? t("forms.uploadingPhotos") : t("forms.savingEllipsis")}>
            {isEdit ? t("forms.saveChanges") : t("admin.rooms.form.create")}
          </Button>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default RoomFormModal;
